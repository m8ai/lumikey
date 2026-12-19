namespace Lumikey.Core.Models;

/// <summary>
/// Vom Benutzer gespeicherte Tastenkürzel-Anleitung: entweder eine geänderte mitgelieferte Anleitung
/// (gleiche Id wie diese) oder eine eigene für ein weiteres Modell.
/// </summary>
public sealed class GuideEntry
{
    public string Id { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string Text { get; set; } = "";
}
