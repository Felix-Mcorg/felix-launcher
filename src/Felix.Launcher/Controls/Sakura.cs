using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Felix.Launcher.Controls;

/// <summary>
/// Mesures partagées par le décor fixe et par l'animation, pour que nuages, pétales et feux d'artifice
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
    private static readonly Dictionary<uint, IBrush> CacheAlpha = new();

    public static IBrush Brush(uint rgb)
    {
        if (!Cache.TryGetValue(rgb, out var brush))
        {
            brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            Cache[rgb] = brush;
        }
        return brush;
    }

    /// <summary>Pinceau semi-transparent. L'opacité (0..1) est arrondie à 16 niveaux pour limiter le cache.</summary>
    public static IBrush BrushAlpha(uint rgb, double opacity)
    {
        var level = (uint)Math.Clamp((int)Math.Round(opacity * 15), 0, 15);
        var key = (level << 24) | (rgb & 0xFFFFFF);
        if (!CacheAlpha.TryGetValue(key, out var brush))
        {
            brush = new SolidColorBrush(Color.FromArgb((byte)(level * 17), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            CacheAlpha[key] = brush;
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

/// <summary>Géométrie du grand arbre, commune au décor (qui la dessine) et à l'animation (lumières, lanternes).</summary>
internal sealed class TreeGeometry
{
    public readonly record struct Blob(double Cx, double Cy, double Rx, double Ry);

    public int Ground { get; private set; }
    public int TreeX { get; private set; }
    public int TrunkHeight { get; private set; }
    public int CrownRow { get; private set; }
    public int TopX { get; private set; }
    public double Unit { get; private set; }
    public List<Blob> Blobs { get; } = new();
    public List<(double Fraction, int Dir, double Length)> BranchSpecs { get; } = new()
    {
        (0.45, -1, 15.0), (0.60, 1, 17.0), (0.78, -1, 11.0),
    };

    public int Lean(int k) => (int)Math.Round(Math.Sin(k / (double)TrunkHeight * 2.4) * 3 * Unit);

    public static TreeGeometry Compute(SakuraLayout layout)
    {
        var g = new TreeGeometry
        {
            Ground = layout.GroundRow,
            Unit = layout.Unit,
            TreeX = (int)Math.Round(layout.TreeCol),
            TrunkHeight = (int)Math.Round(layout.Rows * 0.30),
        };
        g.CrownRow = g.Ground - g.TrunkHeight;
        g.TopX = g.TreeX + g.Lean(g.TrunkHeight);
        var u = g.Unit;

        g.Blobs.Add(new Blob(g.TopX, g.CrownRow - 9 * u, 24 * u, 14 * u));
        g.Blobs.Add(new Blob(g.TopX - 14 * u, g.CrownRow - 3 * u, 14 * u, 9 * u));
        g.Blobs.Add(new Blob(g.TopX + 15 * u, g.CrownRow - 4 * u, 14 * u, 9 * u));
        g.Blobs.Add(new Blob(g.TopX, g.CrownRow - 20 * u, 14 * u, 7 * u));

        foreach (var (fraction, dir, length) in g.BranchSpecs)
        {
            var k0 = (int)(fraction * g.TrunkHeight);
            var x0 = g.TreeX + g.Lean(k0);
            var y0 = g.Ground - k0;
            var len = (int)Math.Round(length * u);
            g.Blobs.Add(new Blob(x0 + dir * len, y0 - (int)(len * 0.6) - 3 * u, 13 * u, 8 * u));
        }
        return g;
    }

    /// <summary>Points où l'on accroche des guirlandes (répartis dans le feuillage).</summary>
    public List<(int X, int Y)> LightPoints()
    {
        var points = new List<(int, int)>();
        var index = 0;
        foreach (var b in Blobs)
        {
            var count = b.Rx > 15 * Unit ? 26 : 12;
            for (var j = 0; j < count; j++)
            {
                var angle = j * 2.399963 + index;
                var r = 0.45 + 0.5 * (j * 0.618034 % 1.0);
                points.Add(((int)Math.Round(b.Cx + Math.Cos(angle) * b.Rx * r), (int)Math.Round(b.Cy + Math.Sin(angle) * b.Ry * r)));
            }
            index++;
        }
        return points;
    }

    /// <summary>Points d'accroche des lanternes (sous le feuillage).</summary>
    public List<(int X, int Y)> LanternPoints()
    {
        var points = new List<(int, int)>();
        foreach (var b in Blobs)
        {
            foreach (var k in new[] { -0.55, 0.55 })
                points.Add(((int)Math.Round(b.Cx + k * b.Rx), (int)Math.Round(b.Cy + b.Ry * 0.72)));
        }
        return points;
    }
}

/// <summary>
/// Le décor fixe : ciel, soleil ou lune, collines, torii, sol et grand cerisier en blocs, aux couleurs du thème.
/// Il n'est redessiné que lorsque la fenêtre change de taille ou de thème.
/// </summary>
public sealed class SakuraScene : Control
{
    public static readonly StyledProperty<SceneTheme?> ThemeProperty =
        AvaloniaProperty.Register<SakuraScene, SceneTheme?>(nameof(Theme));

    private readonly List<(Rect Rect, IBrush Brush)> _blocks = new();
    private Size _builtFor;

    public SakuraScene()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
    }

    public SceneTheme? Theme
    {
        get => GetValue(ThemeProperty);
        set => SetValue(ThemeProperty, value);
    }

    /// <summary>Guirlandes du dernier rendu (lues par l'animation pour les faire clignoter).</summary>
    internal static IReadOnlyList<(int X, int Y, uint Color)> SharedLights { get; private set; } =
        Array.Empty<(int, int, uint)>();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ThemeProperty)
        {
            _builtFor = default;
            InvalidateVisual();
        }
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
            Build(size, Theme ?? SceneThemes.Spring);
            _builtFor = size;
        }

        foreach (var (rect, brush) in _blocks)
            context.FillRectangle(brush, rect);
    }

    private void Build(Size size, SceneTheme theme)
    {
        _blocks.Clear();
        var layout = SakuraLayout.For(size);
        var cell = layout.Cell;
        int cols = layout.Cols, rows = layout.Rows, ground = layout.GroundRow;
        var u = layout.Unit;
        var uu = Math.Max(1, (int)Math.Round(u));
        var snow = theme.Decor.HasFlag(Decor.SnowGround);

        void Add(int col, int row, int w, int h, uint color)
        {
            if (w <= 0 || h <= 0)
                return;
            _blocks.Add((new Rect(col * cell, row * cell, w * cell, h * cell), SakuraPalette.Brush(color)));
        }

        // ---- Ciel : bandes de 2 blocs entre les 4 couleurs du thème
        uint Sky(double t) =>
            t < 0.45 ? SakuraPalette.Lerp(theme.Sky[0], theme.Sky[1], t / 0.45)
            : t < 0.78 ? SakuraPalette.Lerp(theme.Sky[1], theme.Sky[2], (t - 0.45) / 0.33)
            : SakuraPalette.Lerp(theme.Sky[2], theme.Sky[3], (t - 0.78) / 0.22);

        for (var r = 0; r < ground; r += 2)
            Add(0, r, cols, Math.Min(2, ground - r), Sky(r / (double)ground));

        // ---- Étoiles
        for (var i = 0; i < theme.Stars; i++)
            Add((int)(SakuraPalette.Hash(i, 11) * cols), (int)(SakuraPalette.Hash(i, 12) * ground * 0.38), 1, 1, theme.StarColor);

        // ---- Soleil ou lune carré(e), avec son halo
        if (theme.Sun != SunKind.None)
        {
            var sunX = (int)(cols * theme.SunX);
            var sunY = (int)(ground * theme.SunY);
            var s = Math.Max(1, (int)Math.Round(u * theme.SunScale));
            Add(sunX - 7 * s, sunY - 7 * s, 15 * s, 15 * s, theme.SunColors[0]);
            Add(sunX - 5 * s, sunY - 5 * s, 11 * s, 11 * s, theme.SunColors[1]);
            Add(sunX - 3 * s, sunY - 3 * s, 7 * s, 7 * s, theme.SunColors[2]);
            Add(sunX - 2 * s, sunY - 2 * s, 5 * s, 5 * s, theme.SunColors[3]);
            if (theme.Sun == SunKind.Moon)
            {
                // quelques cratères
                Add(sunX - s, sunY - s, s, s, theme.SunColors[1]);
                Add(sunX + s, sunY, s, s, theme.SunColors[1]);
                Add(sunX - 2 * s, sunY + s, s, s, theme.SunColors[1]);
            }
        }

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

        Hills(ground - 9 * u, 5 * u, 0.0, theme.HillFar);
        Hills(ground - 4 * u, 3 * u, 2.2, theme.HillNear);

        // ---- Sol : herbe (ou neige), puis terre
        uint GroundColor(int x, int r)
        {
            var depth = r - ground;
            var h = SakuraPalette.Hash(x, r, 7);
            if (depth == 0)
            {
                if (theme.LitterAmount > 0)
                {
                    var d = Math.Abs(x - layout.TreeCol) / (30.0 * u);
                    if (SakuraPalette.Hash(x, r, 9) < theme.LitterAmount * (0.20 * Math.Max(0, 1.2 - d) + 0.04))
                        return theme.LitterColor;
                }
                return h < 0.33 ? theme.Grass[0] : h < 0.66 ? theme.Grass[1] : theme.Grass[2];
            }
            if (depth == 1)
                return h < 0.5 ? theme.GrassShade[0] : theme.GrassShade[1];
            return h < 0.12 ? theme.Dirt[0] : h < 0.35 ? theme.Dirt[1] : h < 0.7 ? theme.Dirt[2] : theme.Dirt[3];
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

        var tree = TreeGeometry.Compute(layout);
        var treeX = tree.TreeX;

        // ---- Ombre de l'arbre sur l'herbe
        if (!snow)
        {
            for (var x = treeX - (int)(26 * u); x <= treeX + (int)(26 * u); x++)
            {
                if (x >= 0 && x < cols && SakuraPalette.Hash(x, 5, 21) < 0.8)
                    Add(x, ground, 1, 1, SakuraPalette.Lerp(theme.Grass[1], 0x000000, 0.22));
            }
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
        if (snow)
            Add(tx - 2 * uu, ttop - 1, gap + pw + 4 * uu, 1, 0xffffff);

        // ---- Tronc (légèrement penché, il s'affine vers le haut)
        var trunkHeight = tree.TrunkHeight;
        for (var k = 0; k <= trunkHeight; k++)
        {
            var w = Math.Max(2, (int)Math.Round(5 * u - 2 * u * k / (double)trunkHeight));
            var left = treeX + tree.Lean(k) - w / 2;
            var row = ground - k;
            for (var i = 0; i < w; i++)
            {
                var h = SakuraPalette.Hash(left + i, row, 31);
                var color = i == 0 ? theme.Trunk[0] : i == w - 1 ? theme.Trunk[1] : h < 0.5 ? theme.Trunk[2] : theme.Trunk[3];
                Add(left + i, row, 1, 1, color);
            }
        }

        // ---- Branches
        foreach (var (fraction, dir, length) in tree.BranchSpecs)
        {
            var k0 = (int)(fraction * trunkHeight);
            var x0 = treeX + tree.Lean(k0);
            var y0 = ground - k0;
            var len = (int)Math.Round(length * u);
            for (var step = 0; step <= len; step++)
            {
                var x = x0 + dir * step;
                var y = y0 - (int)(step * 0.6);
                var thickness = Math.Max(2, (int)Math.Round(3 * u - step / 6.0));
                for (var dy = 0; dy < thickness; dy++)
                    Add(x, y + dy, 1, 1, SakuraPalette.Hash(x, y + dy, 41) < 0.5 ? theme.Trunk[2] : theme.Trunk[1]);
            }
        }

        // ---- Feuillage : ensemble de bulles aux bords irréguliers
        var blobs = tree.Blobs;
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
                if (theme.LeafDensity < 1.0 && SakuraPalette.Hash(x, y, 12) > theme.LeafDensity)
                    continue; // feuillage clairsemé (automne, hiver)
                leaf[x, y] = true;
            }
        }

        uint LeafColor(int x, int y)
        {
            var h = SakuraPalette.Hash(x, y, 5);
            var above = y > 0 && leaf[x, y - 1];
            var below = leaf[x, y + 1];
            if (!above)
                return theme.Leaf[0];
            if (!below)
                return h < 0.6 ? theme.Leaf[4] : theme.Leaf[5];
            return h < 0.15 ? theme.Leaf[1] : h < 0.55 ? theme.Leaf[2] : theme.Leaf[3];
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

        // ---- Pétales (ou feuilles) qui pendent sous le feuillage
        if (theme.Particle is ParticleKind.Petal or ParticleKind.Leaf or ParticleKind.Heart || theme.LeafDensity >= 0.9)
        {
            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    if (leaf[x, y] && !leaf[x, y + 1] && SakuraPalette.Hash(x, y, 6) < 0.14)
                        Add(x, y + 1, 1, SakuraPalette.Hash(x, y, 8) > 0.5 ? 2 : 1, theme.Leaf[2]);
                }
            }
        }

        // ---- Guirlandes lumineuses (allumées par l'animation) : on mémorise leur emplacement
        var lights = new List<(int, int, uint)>();
        if (theme.Decor.HasFlag(Decor.Lights))
        {
            var index = 0;
            foreach (var (px, py) in tree.LightPoints())
            {
                if (px < 0 || px >= cols || py < 0 || py > ground - 3 || !leaf[px, py])
                    continue;
                var color = theme.LightColors[index++ % theme.LightColors.Length];
                lights.Add((px, py, color));
                Add(px, py, 1, 1, SakuraPalette.Lerp(color, 0x000000, 0.35)); // éteinte : sombre
            }
        }
        SharedLights = lights;

        // ---- Lanternes rouges accrochées aux branches (Nouvel An chinois)
        if (theme.Decor.HasFlag(Decor.Lanterns))
        {
            foreach (var (lx, ly) in tree.LanternPoints())
            {
                if (lx < 2 || lx >= cols - 2 || ly < 2 || ly > ground - 6)
                    continue;
                Add(lx, ly - 2, 1, 2, 0x2b1d2b);          // cordon
                Add(lx - 1, ly, 3, 1, 0xffd23f);          // dessus doré
                Add(lx - 1, ly + 1, 3, 3, 0xe63946);      // corps rouge
                Add(lx, ly + 2, 1, 1, 0xffb347);          // lueur
                Add(lx - 1, ly + 4, 3, 1, 0xffd23f);      // dessous doré
                Add(lx, ly + 5, 1, 2, 0xffd23f);          // gland
            }
        }

        // ---- Cadeaux au pied de l'arbre (Noël)
        if (theme.Decor.HasFlag(Decor.Gifts))
        {
            void Gift(int x, int w, int h, uint body, uint ribbon)
            {
                var top = ground - h;
                Add(x, top, w, h, body);
                Add(x + w / 2, top, 1, h, ribbon);
                Add(x, top + h / 2, w, 1, ribbon);
                Add(x + w / 2 - 1, top - 1, 3, 1, ribbon);
            }

            Gift(treeX - 9 * uu, 4 * uu, 3 * uu, 0xd62839, 0x2a9d4a);
            Gift(treeX - 4 * uu - 1, 3 * uu, 3 * uu, 0x2a9d4a, 0xffd23f);
            Gift(treeX + 5 * uu, 5 * uu, 4 * uu, 0x3b82f6, 0xffffff);
            Gift(treeX + 11 * uu, 3 * uu, 2 * uu, 0xffd23f, 0xd62839);
        }

        // ---- Citrouilles (Halloween)
        if (theme.Decor.HasFlag(Decor.Pumpkins))
        {
            void Pumpkin(int x)
            {
                var w = 5 * uu;
                var h = 4 * uu;
                var top = ground - h;
                Add(x, top, w, h, 0xf07a1a);
                Add(x + w / 2, top, 1, h, 0xc85a10);
                Add(x + w / 2 - 1, top - 1, 2, 1, 0x3a7a2a);
                Add(x + uu, top + uu, uu, uu, 0xffd54a);
                Add(x + w - 2 * uu, top + uu, uu, uu, 0xffd54a);
                Add(x + uu, top + 2 * uu + uu / 2, w - 2 * uu, Math.Max(1, uu / 2 + 1), 0xffd54a);
            }

            Pumpkin(treeX - 14 * uu);
            Pumpkin(treeX + 9 * uu);
            Pumpkin(treeX + 16 * uu);
        }

        // ---- Œufs de Pâques dans l'herbe
        if (theme.Decor.HasFlag(Decor.Eggs))
        {
            var palette = new uint[] { 0xff9ec4, 0xc77dff, 0x7dd6ff, 0xffe14d, 0x8aeb9c, 0xff8a5c };
            for (var x = 0; x < cols; x++)
            {
                if (SakuraPalette.Hash(x, 51) < 0.07)
                {
                    var color = palette[(int)(SakuraPalette.Hash(x, 52) * palette.Length) % palette.Length];
                    Add(x, ground - 1, 2, 1, color);
                    Add(x, ground - 2, 1, 1, SakuraPalette.Lerp(color, 0xffffff, 0.45));
                }
            }
        }

        // ---- Touffes d'herbe (ou de neige) et fleurs au premier plan
        for (var x = 0; x < cols; x++)
        {
            var h = SakuraPalette.Hash(x, 77);
            if (h < 0.03 && theme.Decor.HasFlag(Decor.Flowers))
            {
                var flower = theme.FlowerColors[(int)(SakuraPalette.Hash(x, 79) * theme.FlowerColors.Length) % theme.FlowerColors.Length];
                Add(x, ground - 1, 1, 1, flower);
            }
            else if (h < 0.18)
            {
                var tuft = snow
                    ? (SakuraPalette.Hash(x, 78) < 0.5 ? 0xe9f0fbu : 0xffffffu)
                    : SakuraPalette.Lerp(theme.Grass[1], 0x000000, SakuraPalette.Hash(x, 78) < 0.5 ? 0.05 : 0.2);
                Add(x, ground - 1, 1, 1, tuft);
            }
        }
    }
}

/// <summary>
/// La couche animée : nuages, particules du thème (pétales, feuilles, neige, cœurs, chauves-souris, lucioles, confettis),
/// guirlandes qui clignotent et feux d'artifice. Elle s'arrête (IsActive = false) pendant que le jeu tourne.
/// </summary>
public sealed class SakuraFx : Control
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<SakuraFx, bool>(nameof(IsActive), true);

    public static readonly StyledProperty<SceneTheme?> ThemeProperty =
        AvaloniaProperty.Register<SakuraFx, SceneTheme?>(nameof(Theme));

    private sealed class Particle
    {
        public double X, Y, Vx, Vy, Sway, Freq, Phase, Size, BaseY;
        public uint Color;
    }

    private sealed class Cloud
    {
        public double X, Y, Speed;
        public int Width, Rows;
    }

    private sealed class Spark
    {
        public double X, Y, Vx, Vy, Life;
    }

    private sealed class Rocket
    {
        public double X, Y, Vy, TargetY;
        public uint Color;
        public bool Exploded;
        public readonly List<Spark> Sparks = new();
    }

    private static readonly string[] HeartShape = { " X X ", "XXXXX", "XXXXX", " XXX ", "  X  " };
    private static readonly string[][] BatShapes =
    {
        new[] { "X     X", "XX X XX", " XXXXX " },
        new[] { "  X X  ", " XXXXX ", "XX X XX" },
    };

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _clock = new();
    private readonly Random _random = new(7);
    private readonly List<Particle> _particles = new();
    private readonly List<Cloud> _clouds = new();
    private readonly List<Rocket> _rockets = new();
    private SakuraLayout _layout;
    private Size _builtFor;
    private double _last;
    private double _time;
    private double _nextRocket = 0.8;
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

    public SceneTheme? Theme
    {
        get => GetValue(ThemeProperty);
        set => SetValue(ThemeProperty, value);
    }

    private SceneTheme CurrentTheme => Theme ?? SceneThemes.Spring;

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
        else if (change.Property == ThemeProperty)
        {
            _builtFor = default; // reconstruit les particules au prochain rendu
            InvalidateVisual();
        }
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

    // ------------------------------------------------------------------ mise à jour

    private void Step()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _last, 0, 0.1);
        _last = now;
        _time += dt;

        if (_builtFor.Width > 1)
        {
            var theme = CurrentTheme;
            var scale = _layout.Cell / 14.0;
            var width = _builtFor.Width;
            var height = _builtFor.Height;
            var groundY = _layout.GroundRow * _layout.Cell;

            foreach (var c in _clouds)
            {
                c.X += c.Speed * scale * dt;
                if (c.X > width)
                    c.X = -c.Width * _layout.Cell;
            }

            foreach (var p in _particles)
                UpdateParticle(p, theme, dt, scale, width, height, groundY);

            if (theme.Fireworks)
                UpdateFireworks(theme, dt, scale, width, groundY);
        }

        InvalidateVisual();
    }

    private void UpdateParticle(Particle p, SceneTheme theme, double dt, double scale, double width, double height, double groundY)
    {
        switch (theme.Particle)
        {
            case ParticleKind.Heart:
                p.Y += p.Vy * scale * dt;
                p.X += Math.Sin(_time * p.Freq + p.Phase) * p.Sway * scale * dt;
                if (p.Y < -20)
                    Respawn(p, theme, initial: false);
                break;

            case ParticleKind.Bat:
                p.X += p.Vx * scale * dt;
                p.Y = p.BaseY + Math.Sin(_time * 2.5 + p.Phase) * _layout.Cell * 1.4;
                if (p.X > width + 40)
                    Respawn(p, theme, initial: false);
                break;

            case ParticleKind.Firefly:
                p.X += Math.Cos(_time * 0.7 + p.Phase) * 10 * scale * dt;
                p.Y += Math.Sin(_time * 0.9 + p.Phase * 2) * 7 * scale * dt;
                p.Y = Math.Clamp(p.Y, groundY - _layout.Cell * 18, groundY - _layout.Cell);
                break;

            default: // pétales, feuilles, neige, confettis : ils tombent
                p.Y += p.Vy * scale * dt;
                p.X += (p.Vx + Math.Sin(_time * p.Freq + p.Phase) * p.Sway) * scale * dt;
                if (p.Y > groundY - _random.Next(0, _layout.Cell * 2) || p.X > width + 20 || p.X < -40)
                    Respawn(p, theme, initial: false);
                break;
        }
    }

    private void UpdateFireworks(SceneTheme theme, double dt, double scale, double width, double groundY)
    {
        _nextRocket -= dt;
        if (_nextRocket <= 0 && _rockets.Count < 3)
        {
            _rockets.Add(new Rocket
            {
                X = width * (0.1 + 0.8 * _random.NextDouble()),
                Y = groundY,
                Vy = -(240 + 90 * _random.NextDouble()) * scale,
                TargetY = groundY * (0.10 + 0.28 * _random.NextDouble()),
                Color = theme.FireworkColors[_random.Next(theme.FireworkColors.Length)],
            });
            _nextRocket = 0.9 + 1.4 * _random.NextDouble();
        }

        for (var i = _rockets.Count - 1; i >= 0; i--)
        {
            var rocket = _rockets[i];
            if (!rocket.Exploded)
            {
                rocket.Y += rocket.Vy * dt;
                if (rocket.Y <= rocket.TargetY)
                {
                    rocket.Exploded = true;
                    for (var k = 0; k < 30; k++)
                    {
                        var angle = _random.NextDouble() * Math.PI * 2;
                        var speed = (70 + 90 * _random.NextDouble()) * scale;
                        rocket.Sparks.Add(new Spark
                        {
                            X = rocket.X,
                            Y = rocket.Y,
                            Vx = Math.Cos(angle) * speed,
                            Vy = Math.Sin(angle) * speed,
                            Life = 1.0,
                        });
                    }
                }
                continue;
            }

            var alive = false;
            foreach (var spark in rocket.Sparks)
            {
                spark.Vy += 120 * scale * dt;
                spark.X += spark.Vx * dt;
                spark.Y += spark.Vy * dt;
                spark.Life -= dt / 1.4;
                alive |= spark.Life > 0;
            }
            if (!alive)
                _rockets.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------ construction

    private void Rebuild(Size size)
    {
        var theme = CurrentTheme;
        _builtFor = size;
        _layout = SakuraLayout.For(size);
        _particles.Clear();
        _clouds.Clear();
        _rockets.Clear();

        for (var i = 0; i < theme.Clouds; i++)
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

        if (theme.Particle != ParticleKind.None)
        {
            for (var i = 0; i < theme.ParticleCount; i++)
            {
                var particle = new Particle();
                Respawn(particle, theme, initial: true);
                _particles.Add(particle);
            }
        }
    }

    private void Respawn(Particle p, SceneTheme theme, bool initial)
    {
        var cell = _layout.Cell;
        var width = _builtFor.Width;
        var groundY = _layout.GroundRow * cell;
        var canopyHeight = 16 * _layout.Unit * cell;
        p.Color = theme.ParticleColors[_random.Next(theme.ParticleColors.Length)];
        p.Phase = _random.NextDouble() * Math.PI * 2;
        p.Freq = 1.1 + 1.5 * _random.NextDouble();
        p.Sway = 8 + 16 * _random.NextDouble();
        p.Vx = 10 + 20 * _random.NextDouble();
        p.Vy = 26 + 30 * _random.NextDouble();
        p.Size = Math.Max(2, Math.Round(cell * (0.35 + 0.35 * _random.NextDouble())));

        switch (theme.Particle)
        {
            case ParticleKind.Snow:
                p.X = _random.NextDouble() * width;
                p.Y = initial ? _random.NextDouble() * groundY : -p.Size;
                p.Vx = -6 + 12 * _random.NextDouble();
                p.Vy = 30 + 35 * _random.NextDouble();
                p.Sway = 4 + 8 * _random.NextDouble();
                p.Size = Math.Max(2, Math.Round(cell * (0.22 + 0.3 * _random.NextDouble())));
                break;

            case ParticleKind.Confetti:
                p.X = _random.NextDouble() * width;
                p.Y = initial ? _random.NextDouble() * groundY : -p.Size;
                p.Vx = -10 + 20 * _random.NextDouble();
                p.Vy = 40 + 40 * _random.NextDouble();
                p.Size = Math.Max(2, Math.Round(cell * (0.25 + 0.25 * _random.NextDouble())));
                break;

            case ParticleKind.Leaf:
                p.X = _layout.TreeX + (_random.NextDouble() * 2 - 1) * 30 * _layout.Unit * cell;
                p.Y = initial
                    ? _layout.CanopyTop + _random.NextDouble() * (groundY - _layout.CanopyTop)
                    : _layout.CanopyTop + _random.NextDouble() * canopyHeight;
                p.Size = Math.Max(3, Math.Round(cell * (0.5 + 0.4 * _random.NextDouble())));
                break;

            case ParticleKind.Heart:
                p.X = _random.NextDouble() * width;
                p.Y = initial ? _random.NextDouble() * groundY : groundY + _random.NextDouble() * cell * 3;
                p.Vy = -(22 + 24 * _random.NextDouble());
                p.Sway = 14 + 16 * _random.NextDouble();
                break;

            case ParticleKind.Bat:
                p.X = initial ? _random.NextDouble() * width : -40;
                p.BaseY = _builtFor.Height * (0.08 + 0.35 * _random.NextDouble());
                p.Y = p.BaseY;
                p.Vx = 60 + 50 * _random.NextDouble();
                break;

            case ParticleKind.Firefly:
                p.X = _random.NextDouble() * width;
                p.Y = groundY - cell * (1 + 17 * _random.NextDouble());
                p.Size = Math.Max(2, Math.Round(cell * 0.3));
                break;

            default: // pétales
                p.X = _layout.TreeX + (_random.NextDouble() * 2 - 1) * 30 * _layout.Unit * cell;
                p.Y = initial
                    ? _layout.CanopyTop + _random.NextDouble() * (groundY - _layout.CanopyTop)
                    : _layout.CanopyTop + _random.NextDouble() * canopyHeight;
                break;
        }
    }

    // ------------------------------------------------------------------ dessin

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        if (size.Width < 2 || size.Height < 2)
            return;
        if (size != _builtFor)
            Rebuild(size);

        var theme = CurrentTheme;
        var cell = _layout.Cell;

        foreach (var c in _clouds)
        {
            var x = Math.Round(c.X);
            var y = Math.Round(c.Y);
            var w = c.Width * cell;
            // dessous, corps puis sommet : un nuage en blocs
            context.FillRectangle(SakuraPalette.Brush(theme.CloudColors[1]), new Rect(x, y + cell * (c.Rows - 1), w, cell));
            context.FillRectangle(SakuraPalette.Brush(theme.CloudColors[0]), new Rect(x, y, w, cell * (c.Rows - 1)));
            context.FillRectangle(SakuraPalette.Brush(theme.CloudColors[2]), new Rect(x + cell * 2, y - cell, w - cell * 5, cell));
        }

        if (theme.Decor.HasFlag(Decor.Lights))
        {
            var lights = SakuraScene.SharedLights;
            for (var i = 0; i < lights.Count; i++)
            {
                if (Math.Sin(_time * 2.4 + i * 1.3) <= -0.15)
                    continue; // cette ampoule est éteinte
                var (lx, ly, color) = lights[i];
                context.FillRectangle(SakuraPalette.BrushAlpha(color, 0.22), new Rect((lx - 1) * cell, (ly - 1) * cell, cell * 3, cell * 3));
                context.FillRectangle(SakuraPalette.Brush(color), new Rect(lx * cell, ly * cell, cell, cell));
            }
        }

        foreach (var p in _particles)
            DrawParticle(context, theme, p, cell);

        if (theme.Fireworks)
        {
            foreach (var rocket in _rockets)
            {
                if (!rocket.Exploded)
                {
                    var trail = Math.Max(2, cell * 0.3);
                    context.FillRectangle(SakuraPalette.Brush(0xffffff), new Rect(Math.Round(rocket.X), Math.Round(rocket.Y), trail, trail * 2));
                    continue;
                }
                var sparkSize = Math.Max(2, Math.Round(cell * 0.28));
                foreach (var spark in rocket.Sparks)
                {
                    if (spark.Life <= 0)
                        continue;
                    context.FillRectangle(SakuraPalette.BrushAlpha(rocket.Color, spark.Life),
                        new Rect(Math.Round(spark.X), Math.Round(spark.Y), sparkSize, sparkSize));
                }
            }
        }
    }

    private void DrawParticle(DrawingContext context, SceneTheme theme, Particle p, int cell)
    {
        var x = Math.Round(p.X);
        var y = Math.Round(p.Y);
        switch (theme.Particle)
        {
            case ParticleKind.Heart:
            {
                var sub = Math.Max(2, Math.Round(cell * 0.28));
                var brush = SakuraPalette.Brush(p.Color);
                DrawShape(context, HeartShape, brush, x, y, sub);
                break;
            }
            case ParticleKind.Bat:
            {
                var sub = Math.Max(2, Math.Round(cell * 0.3));
                var frame = (int)(_time * 8 + p.Phase) % 2;
                DrawShape(context, BatShapes[frame], SakuraPalette.Brush(p.Color), x, y, sub);
                break;
            }
            case ParticleKind.Firefly:
            {
                var glow = 0.25 + 0.75 * Math.Max(0, Math.Sin(_time * 2 + p.Phase));
                context.FillRectangle(SakuraPalette.BrushAlpha(p.Color, glow * 0.25), new Rect(x - p.Size, y - p.Size, p.Size * 3, p.Size * 3));
                context.FillRectangle(SakuraPalette.BrushAlpha(p.Color, glow), new Rect(x, y, p.Size, p.Size));
                break;
            }
            default:
                context.FillRectangle(SakuraPalette.Brush(p.Color), new Rect(x, y, p.Size, p.Size));
                break;
        }
    }

    private static void DrawShape(DrawingContext context, string[] shape, IBrush brush, double x, double y, double sub)
    {
        for (var row = 0; row < shape.Length; row++)
        {
            for (var col = 0; col < shape[row].Length; col++)
            {
                if (shape[row][col] == 'X')
                    context.FillRectangle(brush, new Rect(x + col * sub, y + row * sub, sub, sub));
            }
        }
    }
}
