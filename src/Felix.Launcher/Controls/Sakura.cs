using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Felix.Launcher.Controls;

/// <summary>
/// Mesures partagées par le décor fixe et par l'animation, pour que nuages et pétales
/// se placent au bon endroit quelle que soit la taille de la fenêtre.
/// Tout est dessiné en « blocs » (cellules carrées) pour le style Minecraft.
/// </summary>
public readonly record struct SakuraLayout(
    int Cell, int Cols, int Rows, int GroundRow, double Unit, double TreeCol, double TreeX, double CanopyTop)
{
    public static SakuraLayout For(Size size)
    {
        var cell = Math.Max(5, (int)Math.Round(size.Height / 56.0));
        var cols = (int)Math.Ceiling(size.Width / cell) + 1;
        var rows = (int)Math.Ceiling(size.Height / cell) + 1;
        var ground = rows - Math.Max(6, (int)Math.Round(rows * 0.20));
        var unit = rows / 56.0;
        var treeCol = cols * 0.70;
        var canopyTop = (ground - rows * 0.58) * cell;
        return new SakuraLayout(cell, cols, rows, ground, unit, treeCol, treeCol * cell, canopyTop);
    }
}

internal static class SakuraPalette
{
    private static readonly Dictionary<uint, IBrush> Cache = new();

    public static IBrush Brush(uint rgb)
    {
        if (!Cache.TryGetValue(rgb, out var brush))
        {
            brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            Cache[rgb] = brush;
        }
        return brush;
    }

    public static uint Lerp(uint a, uint b, double t)
    {
        int Channel(int shift) => (int)Math.Round(((a >> shift) & 255u) * (1 - t) + ((b >> shift) & 255u) * t);
        return (uint)((Channel(16) << 16) | (Channel(8) << 8) | Channel(0));
    }

    /// <summary>Bruit déterministe entre 0 et 1 : le décor est toujours le même.</summary>
    public static double Hash(int x, int y, int seed = 0)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (double)0x1000000;
        }
    }
}

/// <summary>
/// Le décor fixe : ciel du soir, soleil, collines, torii, sol et grand cerisier japonais en blocs.
/// Il n'est redessiné que lorsque la fenêtre change de taille.
/// </summary>
public sealed class SakuraScene : Control
{
    private readonly List<(Rect Rect, IBrush Brush)> _blocks = new();
    private Size _builtFor;

    public SakuraScene()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        if (size != _builtFor)
            InvalidateVisual();
        return size;
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        if (size.Width < 2 || size.Height < 2)
            return;
        if (size != _builtFor)
        {
            Build(size);
            _builtFor = size;
        }

        foreach (var (rect, brush) in _blocks)
            context.FillRectangle(brush, rect);
    }

    private void Build(Size size)
    {
        _blocks.Clear();
        var layout = SakuraLayout.For(size);
        var cell = layout.Cell;
        int cols = layout.Cols, rows = layout.Rows, ground = layout.GroundRow;
        var u = layout.Unit;
        var uu = Math.Max(1, (int)Math.Round(u));

        void Add(int col, int row, int w, int h, uint color)
        {
            if (w <= 0 || h <= 0)
                return;
            _blocks.Add((new Rect(col * cell, row * cell, w * cell, h * cell), SakuraPalette.Brush(color)));
        }

        // ---- Ciel : bandes de 2 blocs, du violet nuit au rose pêche à l'horizon
        static uint Sky(double t) =>
            t < 0.45 ? SakuraPalette.Lerp(0x1d1840, 0x5b3a78, t / 0.45)
            : t < 0.78 ? SakuraPalette.Lerp(0x5b3a78, 0xd9709a, (t - 0.45) / 0.33)
            : SakuraPalette.Lerp(0xd9709a, 0xffc3a0, (t - 0.78) / 0.22);

        for (var r = 0; r < ground; r += 2)
            Add(0, r, cols, Math.Min(2, ground - r), Sky(r / (double)ground));

        // ---- Étoiles
        for (var i = 0; i < 46; i++)
            Add((int)(SakuraPalette.Hash(i, 11) * cols), (int)(SakuraPalette.Hash(i, 12) * ground * 0.38), 1, 1, 0xe9defa);

        // ---- Soleil carré avec son halo
        var sunX = (int)(cols * 0.36);
        var sunY = (int)(ground * 0.42);
        var s = Math.Max(1, (int)Math.Round(u));
        Add(sunX - 7 * s, sunY - 7 * s, 15 * s, 15 * s, 0x73478a);
        Add(sunX - 5 * s, sunY - 5 * s, 11 * s, 11 * s, 0xa4578f);
        Add(sunX - 3 * s, sunY - 3 * s, 7 * s, 7 * s, 0xf08aa6);
        Add(sunX - 2 * s, sunY - 2 * s, 5 * s, 5 * s, 0xffd9c0);

        // ---- Collines lointaines puis proches
        void Hills(double baseRow, double amp, double phase, uint color)
        {
            int Top(int x) => (int)Math.Round(baseRow + amp * (
                0.5 * Math.Sin(x * 0.05 + 1.3 + phase) +
                0.3 * Math.Sin(x * 0.11 + 4.1 + phase) +
                0.2 * Math.Sin(x * 0.023 + 0.6 + phase)));

            var runStart = 0;
            var runTop = Top(0);
            for (var x = 1; x <= cols; x++)
            {
                var top = x < cols ? Top(x) : int.MinValue;
                if (top == runTop)
                    continue;
                Add(runStart, runTop, x - runStart, Math.Max(1, ground - runTop), color);
                runStart = x;
                runTop = top;
            }
        }

        Hills(ground - 9 * u, 5 * u, 0.0, 0x8d5a98);
        Hills(ground - 4 * u, 3 * u, 2.2, 0x62407e);

        // ---- Sol : herbe (avec des pétales tombés autour de l'arbre), puis terre
        uint GroundColor(int x, int r)
        {
            var depth = r - ground;
            var h = SakuraPalette.Hash(x, r, 7);
            if (depth == 0)
            {
                var d = Math.Abs(x - layout.TreeCol) / (30.0 * u);
                if (SakuraPalette.Hash(x, r, 9) < 0.20 * Math.Max(0, 1.2 - d) + 0.04)
                    return 0xf7b3cf;
                return h < 0.33 ? 0x86c85au : h < 0.66 ? 0x7bbf55u : 0x74b64eu;
            }
            if (depth == 1)
                return h < 0.5 ? 0x5f9e43u : 0x66a847u;
            return h < 0.12 ? 0x5a3a28u : h < 0.35 ? 0x6a4630u : h < 0.7 ? 0x7a5238u : 0x85583cu;
        }

        for (var r = ground; r < rows; r++)
        {
            var runStart = 0;
            var runColor = GroundColor(0, r);
            for (var x = 1; x <= cols; x++)
            {
                var color = x < cols ? GroundColor(x, r) : 0u;
                if (x < cols && color == runColor)
                    continue;
                Add(runStart, r, x - runStart, 1, runColor);
                runStart = x;
                runColor = color;
            }
        }

        // ---- Ombre de l'arbre sur l'herbe
        var treeX = (int)Math.Round(layout.TreeCol);
        for (var x = treeX - (int)(26 * u); x <= treeX + (int)(26 * u); x++)
        {
            if (x >= 0 && x < cols && SakuraPalette.Hash(x, 5, 21) < 0.8)
                Add(x, ground, 1, 1, 0x5a9440);
        }

        // ---- Torii rouge à gauche
        var pw = Math.Max(2, uu * 2);
        var gap = 12 * uu;
        var ph = 14 * uu;
        var tx = (int)(cols * 0.15);
        var ttop = ground - ph;
        Add(tx, ttop, pw, ph + 1, 0xc8423a);
        Add(tx + gap, ttop, pw, ph + 1, 0xc8423a);
        Add(tx, ground - uu, pw, uu + 1, 0x8e2f2a);
        Add(tx + gap, ground - uu, pw, uu + 1, 0x8e2f2a);
        Add(tx, ttop + 4 * uu, gap + pw, Math.Max(1, uu), 0xc8423a);
        Add(tx - 2 * uu, ttop, gap + pw + 4 * uu, Math.Max(2, uu * 2), 0x2b1d2b);
        Add(tx - 3 * uu, ttop - uu, uu * 2, uu, 0x2b1d2b);
        Add(tx + gap + pw + uu, ttop - uu, uu * 2, uu, 0x2b1d2b);

        // ---- Tronc du cerisier (légèrement penché, il s'affine vers le haut)
        var trunkHeight = (int)Math.Round(rows * 0.30);
        var crownRow = ground - trunkHeight;

        int Lean(int k) => (int)Math.Round(Math.Sin(k / (double)trunkHeight * 2.4) * 3 * u);

        for (var k = 0; k <= trunkHeight; k++)
        {
            var w = Math.Max(2, (int)Math.Round(5 * u - 2 * u * k / (double)trunkHeight));
            var left = treeX + Lean(k) - w / 2;
            var row = ground - k;
            for (var i = 0; i < w; i++)
            {
                var h = SakuraPalette.Hash(left + i, row, 31);
                var color = i == 0 ? 0x3a2230u : i == w - 1 ? 0x5e3f4du : h < 0.5 ? 0x4a2e3au : 0x543645u;
                Add(left + i, row, 1, 1, color);
            }
        }

        // ---- Branches
        var topX = treeX + Lean(trunkHeight);
        var blobs = new List<(double Cx, double Cy, double Rx, double Ry)>
        {
            (topX, crownRow - 9 * u, 24 * u, 14 * u),
            (topX - 14 * u, crownRow - 3 * u, 14 * u, 9 * u),
            (topX + 15 * u, crownRow - 4 * u, 14 * u, 9 * u),
            (topX, crownRow - 20 * u, 14 * u, 7 * u),
        };

        foreach (var (fraction, dir, length) in new[] { (0.45, -1, 15.0), (0.60, 1, 17.0), (0.78, -1, 11.0) })
        {
            var k0 = (int)(fraction * trunkHeight);
            var x0 = treeX + Lean(k0);
            var y0 = ground - k0;
            var len = (int)Math.Round(length * u);
            for (var step = 0; step <= len; step++)
            {
                var x = x0 + dir * step;
                var y = y0 - (int)(step * 0.6);
                var thickness = Math.Max(2, (int)Math.Round(3 * u - step / 6.0));
                for (var dy = 0; dy < thickness; dy++)
                    Add(x, y + dy, 1, 1, SakuraPalette.Hash(x, y + dy, 41) < 0.5 ? 0x4a2e3au : 0x5e3f4du);
            }
            blobs.Add((x0 + dir * len, y0 - (int)(len * 0.6) - 3 * u, 13 * u, 8 * u));
        }

        // ---- Feuillage : ensemble de bulles aux bords irréguliers
        var minX = Math.Max(0, (int)Math.Floor(blobs.Min(b => b.Cx - b.Rx)));
        var maxX = Math.Min(cols - 1, (int)Math.Ceiling(blobs.Max(b => b.Cx + b.Rx)));
        var minY = Math.Max(0, (int)Math.Floor(blobs.Min(b => b.Cy - b.Ry)));
        var maxY = Math.Min(ground - 2, (int)Math.Ceiling(blobs.Max(b => b.Cy + b.Ry)));
        var leaf = new bool[cols + 1, rows + 1];

        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var v = double.MaxValue;
                foreach (var b in blobs)
                {
                    var dx = (x + 0.5 - b.Cx) / b.Rx;
                    var dy = (y + 0.5 - b.Cy) / b.Ry;
                    v = Math.Min(v, dx * dx + dy * dy);
                }
                if (v >= 1.0 - 0.55 * SakuraPalette.Hash(x, y, 3))
                    continue;
                if (v > 0.35 && SakuraPalette.Hash(x, y, 4) < 0.08)
                    continue; // petit trou : la lumière passe
                leaf[x, y] = true;
            }
        }

        uint LeafColor(int x, int y)
        {
            var h = SakuraPalette.Hash(x, y, 5);
            var above = y > 0 && leaf[x, y - 1];
            var below = leaf[x, y + 1];
            if (!above)
                return 0xffc9de;
            if (!below)
                return h < 0.6 ? 0xd9689au : 0xe8809fu;
            return h < 0.15 ? 0xffd7e6u : h < 0.55 ? 0xf7a8c8u : 0xee91b6u;
        }

        for (var y = minY; y <= maxY; y++)
        {
            var runStart = -1;
            uint runColor = 0;
            for (var x = minX; x <= maxX + 1; x++)
            {
                var has = x <= maxX && leaf[x, y];
                var color = has ? LeafColor(x, y) : 0u;
                if (runStart >= 0 && (!has || color != runColor))
                {
                    Add(runStart, y, x - runStart, 1, runColor);
                    runStart = -1;
                }
                if (has && runStart < 0)
                {
                    runStart = x;
                    runColor = color;
                }
            }
        }

        // ---- Pétales qui pendent sous le feuillage
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                if (leaf[x, y] && !leaf[x, y + 1] && SakuraPalette.Hash(x, y, 6) < 0.14)
                    Add(x, y + 1, 1, SakuraPalette.Hash(x, y, 8) > 0.5 ? 2 : 1, 0xf7a8c8u);
            }
        }

        // ---- Touffes d'herbe et fleurs au premier plan
        for (var x = 0; x < cols; x++)
        {
            var h = SakuraPalette.Hash(x, 77);
            if (h < 0.03)
                Add(x, ground - 1, 1, 1, 0xff9ec4);
            else if (h < 0.18)
                Add(x, ground - 1, 1, 1, SakuraPalette.Hash(x, 78) < 0.5 ? 0x6fb04cu : 0x5d9c40u);
        }
    }
}

/// <summary>
/// La couche animée : nuages qui dérivent et pétales de cerisier qui tombent.
/// Elle s'arrête toute seule (IsActive = false) pour ne pas consommer de processeur pendant le jeu.
/// </summary>
public sealed class SakuraFx : Control
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<SakuraFx, bool>(nameof(IsActive), true);

    private sealed class Petal
    {
        public double X, Y, Vx, Vy, Sway, Freq, Phase, Size;
        public uint Color;
    }

    private sealed class Cloud
    {
        public double X, Y, Speed;
        public int Width;
        public int Rows;
    }

    private static readonly uint[] PetalColors = { 0xffc9de, 0xf7a8c8, 0xee91b6, 0xffe0ee };

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _clock = new();
    private readonly Random _random = new(7);
    private readonly List<Petal> _petals = new();
    private readonly List<Cloud> _clouds = new();
    private SakuraLayout _layout;
    private Size _builtFor;
    private double _last;
    private double _time;
    private bool _attached;

    public SakuraFx()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => Step();
    }

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        UpdateTimer();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        UpdateTimer();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty)
            UpdateTimer();
    }

    private void UpdateTimer()
    {
        if (_attached && IsActive)
        {
            _clock.Start();
            _last = _clock.Elapsed.TotalSeconds;
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            _clock.Stop();
        }
    }

    private void Step()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _last, 0, 0.1);
        _last = now;
        _time += dt;

        if (_builtFor.Width > 1)
        {
            var scale = _layout.Cell / 14.0;
            var width = _builtFor.Width;
            var groundY = _layout.GroundRow * _layout.Cell;

            foreach (var c in _clouds)
            {
                c.X += c.Speed * scale * dt;
                if (c.X > width)
                    c.X = -c.Width * _layout.Cell;
            }

            foreach (var p in _petals)
            {
                p.Y += p.Vy * scale * dt;
                p.X += (p.Vx + Math.Sin(_time * p.Freq + p.Phase) * p.Sway) * scale * dt;
                if (p.Y > groundY - _random.Next(0, _layout.Cell * 2) || p.X > width + 20)
                    Respawn(p, initial: false);
            }
        }

        InvalidateVisual();
    }

    private void Rebuild(Size size)
    {
        _builtFor = size;
        _layout = SakuraLayout.For(size);
        _petals.Clear();
        _clouds.Clear();

        for (var i = 0; i < 5; i++)
        {
            _clouds.Add(new Cloud
            {
                Width = _random.Next(10, 19),
                Rows = _random.Next(2, 4),
                X = _random.NextDouble() * size.Width,
                Y = _layout.Rows * _layout.Cell * (0.04 + 0.11 * _random.NextDouble()),
                Speed = 5 + 9 * _random.NextDouble(),
            });
        }

        for (var i = 0; i < 60; i++)
        {
            var petal = new Petal();
            Respawn(petal, initial: true);
            _petals.Add(petal);
        }
    }

    private void Respawn(Petal p, bool initial)
    {
        var cell = _layout.Cell;
        var canopyHeight = 16 * _layout.Unit * cell;
        p.X = _layout.TreeX + (_random.NextDouble() * 2 - 1) * 30 * _layout.Unit * cell;
        p.Y = initial
            ? _layout.CanopyTop + _random.NextDouble() * (_layout.GroundRow * cell - _layout.CanopyTop)
            : _layout.CanopyTop + _random.NextDouble() * canopyHeight;
        p.Vx = 10 + 20 * _random.NextDouble();
        p.Vy = 26 + 30 * _random.NextDouble();
        p.Sway = 8 + 16 * _random.NextDouble();
        p.Freq = 1.1 + 1.5 * _random.NextDouble();
        p.Phase = _random.NextDouble() * Math.PI * 2;
        p.Size = Math.Max(2, Math.Round(cell * (0.35 + 0.35 * _random.NextDouble())));
        p.Color = PetalColors[_random.Next(PetalColors.Length)];
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        if (size.Width < 2 || size.Height < 2)
            return;
        if (size != _builtFor)
            Rebuild(size);

        var cell = _layout.Cell;
        foreach (var c in _clouds)
        {
            var x = Math.Round(c.X);
            var y = Math.Round(c.Y);
            var w = c.Width * cell;
            // dessous un peu plus foncé, corps, puis sommet plus clair : un nuage en blocs
            context.FillRectangle(SakuraPalette.Brush(0xd9b4d6), new Rect(x, y + cell * (c.Rows - 1), w, cell));
            context.FillRectangle(SakuraPalette.Brush(0xf3d6ea), new Rect(x, y, w, cell * (c.Rows - 1)));
            context.FillRectangle(SakuraPalette.Brush(0xfff0f8), new Rect(x + cell * 2, y - cell, w - cell * 5, cell));
        }

        foreach (var p in _petals)
            context.FillRectangle(SakuraPalette.Brush(p.Color), new Rect(Math.Round(p.X), Math.Round(p.Y), p.Size, p.Size));
    }
}
