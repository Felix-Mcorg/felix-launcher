using System.Text.RegularExpressions;

namespace Felix.Core.ResourcePacks;

/// <summary>
/// Active une seule fois le pack de ressources du modpack (menu Minecraft aux couleurs du launcher) en l'ajoutant à
/// options.txt. Un fichier repère (.felix-pack-enabled) évite de le réactiver : si le joueur le désactive dans le jeu,
/// son choix est respecté.
/// </summary>
public static class ResourcePackActivator
{
    public const string MarkerFileName = ".felix-pack-enabled";

    /// <summary>Retourne vrai si options.txt a été modifié.</summary>
    public static bool EnsureEnabled(string gameDir, string packFileName)
    {
        var packPath = Path.Combine(gameDir, "resourcepacks", packFileName);
        var marker = Path.Combine(gameDir, MarkerFileName);
        if (!File.Exists(packPath) || File.Exists(marker))
            return false;

        var entry = $"\"file/{packFileName}\"";
        var optionsPath = Path.Combine(gameDir, "options.txt");

        if (!File.Exists(optionsPath))
        {
            File.WriteAllText(optionsPath, $"resourcePacks:[\"vanilla\",{entry}]\nincompatibleResourcePacks:[]\n");
        }
        else
        {
            var lines = File.ReadAllLines(optionsPath).ToList();
            var index = lines.FindIndex(l => l.StartsWith("resourcePacks:", StringComparison.Ordinal));
            if (index < 0)
            {
                lines.Add($"resourcePacks:[\"vanilla\",{entry}]");
            }
            else if (!lines[index].Contains(entry, StringComparison.Ordinal))
            {
                var match = Regex.Match(lines[index], @"^resourcePacks:\[(.*)\]\s*$");
                if (!match.Success)
                    return false; // format inattendu : on ne touche à rien
                var content = match.Groups[1].Value.Trim();
                lines[index] = "resourcePacks:[" + (content.Length == 0 ? entry : content + "," + entry) + "]";
            }
            File.WriteAllLines(optionsPath, lines);
        }

        File.WriteAllText(marker, DateTime.UtcNow.ToString("O"));
        return true;
    }
}
