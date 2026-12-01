using Felix.Core.ResourcePacks;
using Felix.Core.Themes;

namespace Felix.Core.Tests;

public class ThemeCatalogTests
{
    private static string IdFor(int year, int month, int day) => ThemeCatalog.ForDate(new DateOnly(year, month, day)).Id;

    [Theory]
    [InlineData(2026, 12, 1)]
    [InlineData(2026, 12, 15)]
    [InlineData(2026, 12, 26)]
    public void Christmas_runs_from_december_1_to_26(int year, int month, int day) =>
        Assert.Equal("noel", IdFor(year, month, day));

    [Fact]
    public void December_27_to_january_3_is_new_year()
    {
        Assert.Equal("nouvel-an", IdFor(2026, 12, 27));
        Assert.Equal("nouvel-an", IdFor(2027, 1, 1));
        Assert.Equal("nouvel-an", IdFor(2027, 1, 3));
        Assert.NotEqual("nouvel-an", IdFor(2027, 1, 4));
    }

    [Theory]
    [InlineData(2026, 4, 25, "printemps")]
    [InlineData(2026, 8, 10, "ete")]
    [InlineData(2026, 11, 10, "automne")]
    [InlineData(2027, 1, 20, "hiver")]
    public void Seasons_follow_the_calendar(int year, int month, int day, string expected) =>
        Assert.Equal(expected, IdFor(year, month, day));

    [Fact]
    public void Other_holidays_override_the_season()
    {
        Assert.Equal("halloween", IdFor(2026, 10, 31));
        Assert.Equal("saint-valentin", IdFor(2027, 2, 14));
        Assert.Equal("14-juillet", IdFor(2027, 7, 14));
    }

    [Fact]
    public void Easter_2027_is_march_28() => Assert.Equal(new DateOnly(2027, 3, 28), ThemeCatalog.EasterSunday(2027));

    [Fact]
    public void Easter_theme_covers_good_friday_to_easter_monday()
    {
        var easter = ThemeCatalog.EasterSunday(2027);
        Assert.Equal("paques", ThemeCatalog.ForDate(easter.AddDays(-2)).Id);
        Assert.Equal("paques", ThemeCatalog.ForDate(easter.AddDays(1)).Id);
    }

    [Fact]
    public void ChineseNewYear_falls_between_january_21_and_february_21()
    {
        foreach (var year in new[] { 2026, 2027, 2028, 2030 })
        {
            var date = ThemeCatalog.ChineseNewYearDate(year);
            Assert.NotNull(date);
            Assert.InRange(date!.Value.DayNumber, new DateOnly(year, 1, 21).DayNumber, new DateOnly(year, 2, 21).DayNumber);
        }
    }

    [Fact]
    public void ChineseNewYear_theme_is_active_on_the_day_itself()
    {
        var date = ThemeCatalog.ChineseNewYearDate(2030)!.Value;
        // le 12-14 février est réservé à la Saint-Valentin : on teste un jour hors de cette fenêtre
        var day = date.Month == 2 && date.Day is >= 12 and <= 14 ? date.AddDays(-5) : date;
        Assert.Equal("nouvel-an-chinois", ThemeCatalog.ForDate(day).Id);
    }

    [Fact]
    public void Resolve_uses_the_chosen_theme_or_falls_back_to_the_date()
    {
        var summerDay = new DateOnly(2026, 8, 10);
        Assert.Equal("hiver", ThemeCatalog.Resolve("hiver", summerDay).Id);
        Assert.Equal("ete", ThemeCatalog.Resolve("auto", summerDay).Id);
        Assert.Equal("ete", ThemeCatalog.Resolve("inconnu", summerDay).Id);
        Assert.Equal("ete", ThemeCatalog.Resolve(null, summerDay).Id);
    }
}

public class ResourcePackActivatorTests
{
    private static string NewGameDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "felix-pack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "resourcepacks"));
        return dir;
    }

    [Fact]
    public void Creates_options_when_absent()
    {
        var dir = NewGameDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "resourcepacks", "FelixSakura.zip"), "zip");

            Assert.True(ResourcePackActivator.EnsureEnabled(dir, "FelixSakura.zip"));

            var options = File.ReadAllText(Path.Combine(dir, "options.txt"));
            Assert.Contains("resourcePacks:[\"vanilla\",\"file/FelixSakura.zip\"]", options);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Appends_to_existing_list_once_and_respects_later_choices()
    {
        var dir = NewGameDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "resourcepacks", "FelixSakura.zip"), "zip");
            File.WriteAllText(Path.Combine(dir, "options.txt"), "lang:fr_fr\nresourcePacks:[\"vanilla\",\"mod_resources\"]\n");

            Assert.True(ResourcePackActivator.EnsureEnabled(dir, "FelixSakura.zip"));
            Assert.Contains("resourcePacks:[\"vanilla\",\"mod_resources\",\"file/FelixSakura.zip\"]",
                File.ReadAllText(Path.Combine(dir, "options.txt")));

            // le joueur désactive le pack : le launcher ne le remet pas
            File.WriteAllText(Path.Combine(dir, "options.txt"), "resourcePacks:[\"vanilla\"]\n");
            Assert.False(ResourcePackActivator.EnsureEnabled(dir, "FelixSakura.zip"));
            Assert.DoesNotContain("FelixSakura", File.ReadAllText(Path.Combine(dir, "options.txt")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Does_nothing_when_the_pack_is_missing()
    {
        var dir = NewGameDir();
        try
        {
            Assert.False(ResourcePackActivator.EnsureEnabled(dir, "FelixSakura.zip"));
            Assert.False(File.Exists(Path.Combine(dir, "options.txt")));
        }
        finally { Directory.Delete(dir, true); }
    }
}
