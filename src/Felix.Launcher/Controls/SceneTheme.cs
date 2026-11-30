namespace Felix.Launcher.Controls;

public enum SunKind { None, Sun, Moon }

public enum ParticleKind { None, Petal, Leaf, Snow, Heart, Bat, Firefly, Confetti }

[Flags]
public enum Decor
{
    None = 0,
    Lanterns = 1,
    Lights = 2,
    Gifts = 4,
    Pumpkins = 8,
    Eggs = 16,
    Flowers = 32,
    SnowGround = 64,
}

/// <summary>
/// Tout ce qui change d'un thème à l'autre : couleurs du ciel, du sol, du feuillage, particules, décorations
/// et couleur d'accent de l'interface. Les thèmes sont des variantes du thème « printemps » (with { ... }).
/// Le choix du thème selon la date est dans Felix.Core (ThemeCatalog).
/// </summary>
public sealed record SceneTheme
{
    public string Id { get; init; } = "printemps";

    // ---- ciel
    public uint[] Sky { get; init; } = { 0x1d1840, 0x5b3a78, 0xd9709a, 0xffc3a0 };
    public int Stars { get; init; } = 46;
    public uint StarColor { get; init; } = 0xe9defa;
    public SunKind Sun { get; init; } = SunKind.Sun;
    public uint[] SunColors { get; init; } = { 0x73478a, 0xa4578f, 0xf08aa6, 0xffd9c0 };
    public double SunX { get; init; } = 0.36;
    public double SunY { get; init; } = 0.42;
    public double SunScale { get; init; } = 1.0;
    public int Clouds { get; init; } = 5;
    public uint[] CloudColors { get; init; } = { 0xf3d6ea, 0xd9b4d6, 0xfff0f8 }; // corps, dessous, sommet

    // ---- décor
    public uint HillFar { get; init; } = 0x8d5a98;
    public uint HillNear { get; init; } = 0x62407e;
    public uint[] Grass { get; init; } = { 0x86c85a, 0x7bbf55, 0x74b64e };
    public uint[] GrassShade { get; init; } = { 0x5f9e43, 0x66a847 };
    public uint[] Dirt { get; init; } = { 0x5a3a28, 0x6a4630, 0x7a5238, 0x85583c };

    /// <summary>Pétales ou feuilles tombés au sol (0 = aucun).</summary>
    public uint LitterColor { get; init; } = 0xf7b3cf;
    public double LitterAmount { get; init; } = 1.0;

    // ---- arbre
    public uint[] Trunk { get; init; } = { 0x3a2230, 0x5e3f4d, 0x4a2e3a, 0x543645 };

    /// <summary>Feuillage : sommet, clair, moyen A, moyen B, ombre A, ombre B.</summary>
    public uint[] Leaf { get; init; } = { 0xffc9de, 0xffd7e6, 0xf7a8c8, 0xee91b6, 0xd9689a, 0xe8809f };
    public double LeafDensity { get; init; } = 1.0;

    // ---- animation
    public ParticleKind Particle { get; init; } = ParticleKind.Petal;
    public uint[] ParticleColors { get; init; } = { 0xffc9de, 0xf7a8c8, 0xee91b6, 0xffe0ee };
    public int ParticleCount { get; init; } = 60;
    public bool Fireworks { get; init; }
    public uint[] FireworkColors { get; init; } = { 0xffd23f, 0xff5d8f, 0x4cc9f0, 0xffffff };

    // ---- décorations
    public Decor Decor { get; init; } = Decor.Flowers;
    public uint[] FlowerColors { get; init; } = { 0xff9ec4 };
    public uint[] LightColors { get; init; } = { 0xff3b3b, 0xffd43b, 0x3bd1ff, 0x6bff7a, 0xff7bd9 };

    // ---- interface : le reste des couleurs (survol, bord, verre...) en est déduit
    public uint Accent { get; init; } = 0xff8fb8;
    public uint Base { get; init; } = 0x211733;
}

public static class SceneThemes
{
    public static readonly SceneTheme Spring = new();

    public static readonly SceneTheme Summer = Spring with
    {
        Id = "ete",
        Sky = new uint[] { 0x2a6fd6, 0x58a6ee, 0x9fd4f7, 0xfff2c8 },
        Stars = 0,
        SunColors = new uint[] { 0x9ccdf4, 0xcfe8f8, 0xfff3b0, 0xfffbe0 },
        SunX = 0.30, SunY = 0.30,
        CloudColors = new uint[] { 0xffffff, 0xdbe9f5, 0xffffff },
        HillFar = 0x7fb6c8, HillNear = 0x4f9a6a,
        Grass = new uint[] { 0x5fc24a, 0x56b843, 0x4eae3c },
        GrassShade = new uint[] { 0x3f9a35, 0x45a33a },
        LitterColor = 0, LitterAmount = 0,
        Trunk = new uint[] { 0x3a2a20, 0x5a4030, 0x4a3626, 0x523a2b },
        Leaf = new uint[] { 0x8fe36b, 0x7bd25a, 0x5fbf45, 0x4aa83a, 0x2f8a2e, 0x3a9a34 },
        Particle = ParticleKind.Firefly,
        ParticleColors = new uint[] { 0xfff6a0, 0xd8ff7a },
        ParticleCount = 26,
        Decor = Decor.Flowers,
        FlowerColors = new uint[] { 0xffe14d, 0xffffff, 0xff6fa0 },
        Accent = 0xffb703, Base = 0x0f2a3d,
    };

    public static readonly SceneTheme Autumn = Spring with
    {
        Id = "automne",
        Sky = new uint[] { 0x2b1a2e, 0x7a3a3a, 0xe0803a, 0xffd08a },
        Stars = 12,
        SunColors = new uint[] { 0x8a4a3a, 0xc86a3a, 0xf0a04a, 0xffe0a0 },
        CloudColors = new uint[] { 0xe9b9a0, 0xc48a78, 0xffe3c8 },
        HillFar = 0x9a5a48, HillNear = 0x6a3a38,
        Grass = new uint[] { 0xa8b84a, 0x9fae44, 0x92a23e },
        GrassShade = new uint[] { 0x7f8c33, 0x889638 },
        LitterColor = 0xd9742a, LitterAmount = 0.9,
        Trunk = new uint[] { 0x2e1c16, 0x5a3a2a, 0x44281c, 0x4e3022 },
        Leaf = new uint[] { 0xffc84a, 0xffb13a, 0xe8782a, 0xc9531f, 0x9c3a18, 0xb44a1c },
        LeafDensity = 0.88,
        Particle = ParticleKind.Leaf,
        ParticleColors = new uint[] { 0xe8782a, 0xc9531f, 0xffb13a, 0xa8381a },
        ParticleCount = 45,
        Decor = Decor.None,
        Accent = 0xff9f43, Base = 0x2a1a14,
    };

    public static readonly SceneTheme Winter = Spring with
    {
        Id = "hiver",
        Sky = new uint[] { 0x0c1430, 0x1f3560, 0x5b84b8, 0xcfe3f5 },
        Stars = 70, StarColor = 0xffffff,
        Sun = SunKind.Moon,
        SunColors = new uint[] { 0x2a3f6a, 0x5a76a6, 0xdfe9f7, 0xffffff },
        CloudColors = new uint[] { 0x9fb3d4, 0x7a90b8, 0xd4e0f2 },
        HillFar = 0x8fa5c8, HillNear = 0x6a82aa,
        Grass = new uint[] { 0xffffff, 0xf4f8ff, 0xe9f0fb },
        GrassShade = new uint[] { 0xd9e4f3, 0xcfdcee },
        Dirt = new uint[] { 0x56627a, 0x606c84, 0x6c7890, 0x76829a },
        LitterColor = 0, LitterAmount = 0,
        Trunk = new uint[] { 0x2a1f26, 0x56404a, 0x40303a, 0x4a3842 },
        Leaf = new uint[] { 0xffffff, 0xeaf3ff, 0xcfe0f5, 0xb4cdea, 0x8fb0d8, 0x9fbbe0 },
        LeafDensity = 0.55,
        Particle = ParticleKind.Snow,
        ParticleColors = new uint[] { 0xffffff, 0xe6f0ff },
        ParticleCount = 110,
        Decor = Decor.SnowGround,
        Accent = 0x8fd3ff, Base = 0x0f1a30,
    };

    public static readonly SceneTheme Christmas = Winter with
    {
        Id = "noel",
        Leaf = new uint[] { 0xffffff, 0x4cae5a, 0x2f9248, 0x1f7a3a, 0x155a2a, 0x1b6a32 },
        LeafDensity = 0.95,
        Decor = Decor.SnowGround | Decor.Lights | Decor.Gifts,
        Accent = 0xe63946, Base = 0x1f1118,
    };

    public static readonly SceneTheme NewYear = Winter with
    {
        Id = "nouvel-an",
        Sky = new uint[] { 0x05060f, 0x0d1230, 0x1c2552, 0x3a3470 },
        Stars = 90,
        Clouds = 0,
        HillFar = 0x2b3358, HillNear = 0x1c2244,
        Particle = ParticleKind.Confetti,
        ParticleColors = new uint[] { 0xffd23f, 0xff5d8f, 0x4cc9f0, 0xffffff, 0x80ed99 },
        ParticleCount = 70,
        Fireworks = true,
        Decor = Decor.SnowGround | Decor.Lights,
        LightColors = new uint[] { 0xffd23f, 0xfff2a8 },
        Accent = 0xffd23f, Base = 0x0a0f26,
    };

    public static readonly SceneTheme ChineseNewYear = Spring with
    {
        Id = "nouvel-an-chinois",
        Sky = new uint[] { 0x2a0a10, 0x6a1020, 0xc4301f, 0xffb04a },
        Stars = 20, StarColor = 0xffe0a0,
        SunColors = new uint[] { 0x7a2a1c, 0xb23a1f, 0xf0a030, 0xffe08a },
        CloudColors = new uint[] { 0xc4604a, 0x8f3a34, 0xffb070 },
        HillFar = 0x8a2c2c, HillNear = 0x5a1a22,
        Grass = new uint[] { 0x6aa44a, 0x619b44, 0x58923e },
        GrassShade = new uint[] { 0x4a7f35, 0x50873a },
        LitterColor = 0xffd23f, LitterAmount = 0.5,
        Leaf = new uint[] { 0xffd23f, 0xff6a4a, 0xe63946, 0xc1272d, 0x8f1d24, 0xa8232b },
        Particle = ParticleKind.Petal,
        ParticleColors = new uint[] { 0xe63946, 0xffd23f, 0xff8a5c },
        ParticleCount = 55,
        Fireworks = true,
        FireworkColors = new uint[] { 0xffd23f, 0xe63946, 0xff8a5c, 0xffffff },
        Decor = Decor.Lanterns,
        Accent = 0xe63946, Base = 0x240c12,
    };

    public static readonly SceneTheme Valentine = Spring with
    {
        Id = "saint-valentin",
        Sky = new uint[] { 0x2a0f2e, 0x7a2a5e, 0xe0608a, 0xffc0cf },
        SunColors = new uint[] { 0x9a3a6a, 0xd2507a, 0xff8aa8, 0xffe0e8 },
        CloudColors = new uint[] { 0xf6c0d4, 0xd994b2, 0xffe3ee },
        HillFar = 0xb05a8a, HillNear = 0x7a3a6a,
        LitterColor = 0xff9ec4,
        Leaf = new uint[] { 0xffc2d6, 0xffa6c4, 0xff7fa6, 0xe85a8a, 0xc23a6a, 0xd44a7a },
        Particle = ParticleKind.Heart,
        ParticleColors = new uint[] { 0xff4d7a, 0xff8fb0, 0xffd0dc },
        ParticleCount = 22,
        Decor = Decor.Flowers,
        FlowerColors = new uint[] { 0xff4d7a, 0xffffff },
        Accent = 0xff4d8d, Base = 0x2a1030,
    };

    public static readonly SceneTheme Easter = Spring with
    {
        Id = "paques",
        Sky = new uint[] { 0x6fb6e8, 0xa6d4f2, 0xd8ecf8, 0xfff4c8 },
        Stars = 0,
        SunColors = new uint[] { 0xcfe8f8, 0xe9f4fb, 0xfff0a8, 0xfffbe0 },
        SunX = 0.28, SunY = 0.30,
        CloudColors = new uint[] { 0xffffff, 0xe3eef8, 0xffffff },
        HillFar = 0x9ccfae, HillNear = 0x74b98e,
        Grass = new uint[] { 0x8fdc6a, 0x86d262, 0x7cc85a },
        GrassShade = new uint[] { 0x62b04a, 0x6aba50 },
        LitterColor = 0xffd1e8, LitterAmount = 0.35,
        Leaf = new uint[] { 0xfff0fa, 0xf9d6ee, 0xf4bfe0, 0xe8a4d2, 0xcf8bbd, 0xdc97c8 },
        ParticleColors = new uint[] { 0xffe6f2, 0xe8d5ff, 0xd5f5e3, 0xfff3b8 },
        ParticleCount = 40,
        Decor = Decor.Eggs | Decor.Flowers,
        FlowerColors = new uint[] { 0xffe14d, 0xffffff, 0xc77dff },
        Accent = 0xb388ff, Base = 0x1c1a38,
    };

    public static readonly SceneTheme Halloween = Spring with
    {
        Id = "halloween",
        Sky = new uint[] { 0x0b0614, 0x2a0f3d, 0x7a2a4a, 0xff8a2a },
        Stars = 40,
        SunColors = new uint[] { 0x5a2a3a, 0xa0452a, 0xff8a2a, 0xffd070 },
        SunX = 0.30, SunY = 0.40, SunScale = 1.5,
        CloudColors = new uint[] { 0x3a2048, 0x24122f, 0x6a3a5a },
        HillFar = 0x3a1f4a, HillNear = 0x24122f,
        Grass = new uint[] { 0x4f7a3a, 0x486f35, 0x42642f },
        GrassShade = new uint[] { 0x375a2a, 0x3d6230 },
        LitterColor = 0xff8a2a, LitterAmount = 0.25,
        Trunk = new uint[] { 0x1a1018, 0x3a2a36, 0x2a1c26, 0x32222e },
        Leaf = new uint[] { 0xffb04a, 0x9a5ab0, 0x7a3a98, 0x5a2a78, 0x3a1a52, 0x4a2262 },
        LeafDensity = 0.75,
        Particle = ParticleKind.Bat,
        ParticleColors = new uint[] { 0x14091c },
        ParticleCount = 7,
        Decor = Decor.Pumpkins,
        Accent = 0xff8a1f, Base = 0x120a1c,
    };

    public static readonly SceneTheme Bastille = Summer with
    {
        Id = "14-juillet",
        Sky = new uint[] { 0x070b25, 0x12205a, 0x2a4a9a, 0x8aa8e0 },
        Stars = 60, StarColor = 0xffffff,
        Sun = SunKind.Moon,
        SunColors = new uint[] { 0x1e2c6a, 0x4a60a8, 0xdfe9f7, 0xffffff },
        Clouds = 0,
        HillFar = 0x2f4080, HillNear = 0x1e2a5e,
        Grass = new uint[] { 0x4a9a46, 0x449040, 0x3e853a },
        GrassShade = new uint[] { 0x2f7a30, 0x358236 },
        Leaf = new uint[] { 0x6fd36b, 0x58bf55, 0x45a843, 0x358f34, 0x24742a, 0x2c7e2f },
        Particle = ParticleKind.Confetti,
        ParticleColors = new uint[] { 0x2a5fe0, 0xffffff, 0xe63946 },
        ParticleCount = 40,
        Fireworks = true,
        FireworkColors = new uint[] { 0x2a5fe0, 0xffffff, 0xe63946 },
        Decor = Decor.Flowers,
        FlowerColors = new uint[] { 0x2a5fe0, 0xffffff, 0xe63946 },
        Accent = 0x3b82f6, Base = 0x0a1030,
    };

    public static SceneTheme Get(string? id) => id switch
    {
        "ete" => Summer,
        "automne" => Autumn,
        "hiver" => Winter,
        "noel" => Christmas,
        "nouvel-an" => NewYear,
        "nouvel-an-chinois" => ChineseNewYear,
        "saint-valentin" => Valentine,
        "paques" => Easter,
        "halloween" => Halloween,
        "14-juillet" => Bastille,
        _ => Spring,
    };
}
