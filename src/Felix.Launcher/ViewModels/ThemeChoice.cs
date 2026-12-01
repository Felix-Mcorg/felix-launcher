namespace Felix.Launcher.ViewModels;

/// <summary>Une ligne de la liste des thèmes (Paramètres > Apparence).</summary>
public sealed class ThemeChoice
{
    public ThemeChoice(string id, string label)
    {
        Id = id;
        Label = label;
    }

    public string Id { get; }
    public string Label { get; }

    public override string ToString() => Label;
}
