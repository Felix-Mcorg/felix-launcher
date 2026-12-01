using System.Globalization;

namespace Felix.Core.Themes;

public enum ThemeKind { Season, Holiday }

public sealed record ThemeInfo(string Id, string Name, ThemeKind Kind, string When);

/// <summary>
/// Les thèmes du launcher et le choix automatique selon la date.
/// Les fêtes passent avant les saisons ; Noël va du 1er au 26 décembre.
/// </summary>
public static class ThemeCatalog
{
    /// <summary>Valeur du réglage « thème » quand le joueur laisse le launcher choisir selon la date.</summary>
    public const string Auto = "auto";

    public static readonly ThemeInfo Spring = new("printemps", "Printemps", ThemeKind.Season, "du 20 mars au 20 juin");
    public static readonly ThemeInfo Summer = new("ete", "Été", ThemeKind.Season, "du 21 juin au 22 septembre");
    public static readonly ThemeInfo Autumn = new("automne", "Automne", ThemeKind.Season, "du 23 septembre au 20 décembre");
    public static readonly ThemeInfo Winter = new("hiver", "Hiver", ThemeKind.Season, "du 21 décembre au 19 mars");

    public static readonly ThemeInfo Christmas = new("noel", "Noël", ThemeKind.Holiday, "du 1er au 26 décembre");
    public static readonly ThemeInfo NewYear = new("nouvel-an", "Nouvel An", ThemeKind.Holiday, "du 27 décembre au 3 janvier");
    public static readonly ThemeInfo Valentine = new("saint-valentin", "Saint-Valentin", ThemeKind.Holiday, "du 12 au 14 février");
    public static readonly ThemeInfo ChineseNewYear = new("nouvel-an-chinois", "Nouvel An chinois", ThemeKind.Holiday,
        "2 jours avant jusqu'à la fête des Lanternes (15 jours après)");
    public static readonly ThemeInfo Easter = new("paques", "Pâques", ThemeKind.Holiday, "du vendredi au lundi de Pâques");
    public static readonly ThemeInfo Bastille = new("14-juillet", "Fête nationale (14 juillet)", ThemeKind.Holiday, "du 12 au 14 juillet");
    public static readonly ThemeInfo Halloween = new("halloween", "Halloween", ThemeKind.Holiday, "du 24 octobre au 1er novembre");

    public static IReadOnlyList<ThemeInfo> All { get; } = new[]
    {
        Spring, Summer, Autumn, Winter,
        Christmas, NewYear, ChineseNewYear, Valentine, Easter, Halloween, Bastille,
    };

    /// <summary>Le thème demandé ; si l'identifiant est inconnu ou « auto », celui de la date donnée.</summary>
    public static ThemeInfo Resolve(string? id, DateOnly today)
    {
        if (!string.IsNullOrEmpty(id) && !id.Equals(Auto, StringComparison.OrdinalIgnoreCase))
        {
            var chosen = All.FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null)
                return chosen;
        }
        return ForDate(today);
    }

    public static ThemeInfo ForDate(DateOnly date)
    {
        var md = date.Month * 100 + date.Day;

        if (date.Month == 12 && date.Day <= 26)
            return Christmas;
        if (md >= 1227 || md <= 103)
            return NewYear;
        if (md is >= 212 and <= 214)
            return Valentine;

        if (ChineseNewYearDate(date.Year) is { } cny
            && date >= cny.AddDays(-2) && date <= cny.AddDays(14))
            return ChineseNewYear;

        var easter = EasterSunday(date.Year);
        if (date >= easter.AddDays(-2) && date <= easter.AddDays(1))
            return Easter;

        if (md is >= 712 and <= 714)
            return Bastille;
        if (md is >= 1024 and <= 1031 || md == 1101)
            return Halloween;

        return SeasonFor(md);
    }

    private static ThemeInfo SeasonFor(int md) =>
        md is >= 320 and <= 620 ? Spring
        : md is >= 621 and <= 922 ? Summer
        : md is >= 923 and <= 1220 ? Autumn
        : Winter;

    /// <summary>Dimanche de Pâques (calendrier grégorien).</summary>
    public static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }

    /// <summary>Premier jour de l'année lunaire chinoise (entre le 21 janvier et le 20 février), pour 1902-2100.</summary>
    public static DateOnly? ChineseNewYearDate(int year)
    {
        if (year is < 1902 or > 2100)
            return null;
        try
        {
            var date = new ChineseLunisolarCalendar().ToDateTime(year, 1, 1, 0, 0, 0, 0);
            return DateOnly.FromDateTime(date);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
