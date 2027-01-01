using Fortissimo.Shared;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Terminagenda
{
    [Parameter, EditorRequired] public IReadOnlyList<TerminMitZusagenDto> Termine { get; set; } = [];

    /// Die Aufloesung liegt bei der Seite, nicht hier: Sie haelt Terminarten und Kunden
    /// ohnehin fuer die Tabelle und soll sie nicht ein zweites Mal laden.
    [Parameter, EditorRequired] public Func<TerminMitZusagenDto, string> TerminartText { get; set; } = null!;

    /// `null` heisst "kein Kunde" - die Zweitzeile laesst ihn dann ganz weg.
    [Parameter, EditorRequired] public Func<TerminMitZusagenDto, string?> KundeText { get; set; } = null!;

    /// Einmal je Aufbau festgehalten, nicht bei jedem Rendern: Ein "heute", das sich
    /// waehrend des Betrachtens aendert, liesse die Hervorhebung springen.
    private readonly string laufenderMonat = Monatsgruppen.LaufenderMonat();

    private IReadOnlyList<Monatsgruppe> Gruppen => Monatsgruppen.NachMonat(Termine);

    /// Stornierte Termine werden zurueckgenommen, nicht bunter gemacht: gedaempft und mit
    /// durchgestrichenem Titel. So bleibt Farbe ein Signal fuer das, was Aufmerksamkeit
    /// braucht.
    private static string Zeilenklasse(TerminMitZusagenDto termin) =>
        termin.Status == TerminStatus.STORNIERT
            ? "fs-agendazeile fs-agenda-storniert"
            : "fs-agendazeile";

    /// Der Farbton der Statusmarke. Der Klartext steht IMMER daneben - der Zustand haengt
    /// nie allein an der Farbe (globale Vorgabe, Zugaenglichkeit).
    private static string Ton(TerminStatus status) => status switch
    {
        TerminStatus.BESTAETIGT => "gut",
        TerminStatus.STORNIERT => "kritisch",
        TerminStatus.DURCHGEFUEHRT or TerminStatus.ABGESCHLOSSEN => "neutral",
        _ => "offen",
    };

    /// Terminart, Kunde, Auftrittsort und Uhrzeit - was gesetzt ist, durch Mittelpunkte
    /// getrennt. "Keiner" ist ein Platzhalter-Kunde aus dem Altsystem fuer interne Termine
    /// und in der Zeile nur Rauschen.
    private string Zweitzeile(TerminMitZusagenDto termin)
    {
        var kunde = KundeText(termin);
        var echterKunde = kunde is not null && !string.Equals(kunde, "Keiner", StringComparison.CurrentCultureIgnoreCase)
            ? kunde : null;

        List<string> teile = [TerminartText(termin)];
        if (echterKunde is not null) teile.Add(echterKunde);
        if (termin.Auftrittsort is { Length: > 0 } ort) teile.Add(ort);
        if (termin.AuftrittsortUhrzeit is { Length: > 0 } zeit) teile.Add($"{zeit} Uhr");
        return string.Join(" · ", teile);
    }
}
