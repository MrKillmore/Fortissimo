using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class StatistikKopf
{
    /// Die Kennung des aktiven Bereichs - "uebersicht", "mitglieder", "termine",
    /// "zuverlaessigkeit", "probenplanung", "ausruestung", "notenarchiv". Ein Tippfehler
    /// faellt sofort auf: Dann ist KEIN Knopf hervorgehoben, und StatistikKopfTests sichert
    /// genau einen zu.
    [Parameter, EditorRequired] public string Aktiv { get; set; } = null!;

    /// **Eine Statistik-Seite traegt sich hier ein, nirgends sonst** - dieselbe Regel wie
    /// bei NavGruppen in VerwaltungNavigation.razor.cs.
    private static readonly (string Kennung, string Text, string Ziel)[] Bereiche =
    [
        ("uebersicht", "Überblick", "/statistik"),
        ("mitglieder", "Mitglieder", "/statistik/mitglieder"),
        ("termine", "Termine", "/statistik/termine"),
        ("zuverlaessigkeit", "Zuverlässigkeit", "/statistik/zuverlaessigkeit"),
        ("probenplanung", "Proben", "/statistik/probenplanung"),
        ("ausruestung", "Ausrüstung", "/statistik/ausruestung"),
        ("notenarchiv", "Notenarchiv", "/statistik/notenarchiv"),
    ];

    private static readonly Dictionary<string, object> Aktuell = new() { ["aria-current"] = "page" };

    private static readonly Dictionary<string, object> Nichts = [];

    /// Entweder `aria-current="page"` oder gar kein Attribut - zwei feste Woerterbuecher
    /// statt eines neuen je Rendervorgang.
    private static Dictionary<string, object> Auszeichnung(bool ist) => ist ? Aktuell : Nichts;
}
