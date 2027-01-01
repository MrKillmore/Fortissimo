using Fortissimo.Api.Mein;
using Fortissimo.Shared;
using Fortissimo.Shared.Mein;

namespace Fortissimo.Api.Tests.Mein;

/// <summary>
/// Prüft die Spalten und Zeilen der druckbaren Terminliste des Mitgliederbereichs.
/// </summary>
public class MeinTerminlisteTests
{
    private static MeinTerminDto Termin(
        string bezeichnung, ZusageStatus status, string? fuerName = null, string? treffpunkt = null,
        string? treffpunktUhrzeit = null, string? auftrittsort = null, string? auftrittsortUhrzeit = null) =>
        new(1, status, 1, fuerName, new DateTime(2026, 6, 10, 0, 0, 0, DateTimeKind.Utc), true,
            new MeinTerminInfoDto(1, bezeichnung, new DateTime(2026, 6, 13, 0, 0, 0, DateTimeKind.Utc), "Umzug",
                auftrittsort, auftrittsortUhrzeit, treffpunkt, treffpunktUhrzeit, null, null, null));

    /// <summary>Ohne Termine für Kinder bleibt die Spalte „Für“ weg.</summary>
    [Test]
    public void Spalten_ohne_Kind_haben_keine_Fuer_Spalte()
    {
        var spalten = MeinTerminliste.Spalten([Termin("Sommerfest", ZusageStatus.OFFEN)]);

        Assert.That(spalten, Is.EqualTo(new[] { "Datum", "Termin", "Art", "Treffpunkt", "Auftritt", "Antwort" }));
    }

    /// <summary>Gilt ein Termin für ein Kind, kommt die Spalte „Für“ hinzu, und jede Zeile hat sie.</summary>
    [Test]
    public void Spalten_und_Zeilen_haben_mit_Kind_eine_Fuer_Spalte()
    {
        List<MeinTerminDto> termine = [Termin("Sommerfest", ZusageStatus.OFFEN), Termin("Umzug", ZusageStatus.ZUGESAGT, "Anna Muster")];

        var spalten = MeinTerminliste.Spalten(termine);
        var zeilen = MeinTerminliste.Zeilen(termine);

        Assert.That(spalten[1], Is.EqualTo("Für"));
        Assert.That(zeilen.Select(z => z.Count), Is.All.EqualTo(spalten.Count));
        Assert.That(zeilen[0][1], Is.EqualTo(""));
        Assert.That(zeilen[1][1], Is.EqualTo("Anna Muster"));
    }

    /// <summary>Datum mit Wochentag, Uhrzeit vor dem Ort und die Antwort im Klartext.</summary>
    [Test]
    public void Zeile_zeigt_Datum_Ort_mit_Uhrzeit_und_Antwort()
    {
        var zeilen = MeinTerminliste.Zeilen([
            Termin("Sommerfest", ZusageStatus.ZUGESAGT, treffpunkt: "Vereinsheim", treffpunktUhrzeit: "13:30",
                auftrittsort: "Marktplatz", auftrittsortUhrzeit: "15:00")]);

        Assert.That(zeilen[0], Is.EqualTo(new[]
        {
            "Sa, 13.06.2026", "Sommerfest", "Umzug", "13:30 Uhr, Vereinsheim", "15:00 Uhr, Marktplatz", "Zugesagt",
        }));
    }

    /// <summary>Fehlende Orte und Uhrzeiten ergeben leere Felder statt Platzhaltertexte.</summary>
    [Test]
    public void Zeile_laesst_fehlende_Angaben_leer_und_nennt_Offen_und_Abgesagt()
    {
        var zeilen = MeinTerminliste.Zeilen([
            Termin("A", ZusageStatus.OFFEN), Termin("B", ZusageStatus.ABGESAGT, treffpunktUhrzeit: "10:00")]);

        Assert.That(zeilen[0][3], Is.EqualTo(""));
        Assert.That(zeilen[0][5], Is.EqualTo("Offen"));
        Assert.That(zeilen[1][3], Is.EqualTo("10:00"));
        Assert.That(zeilen[1][5], Is.EqualTo("Abgesagt"));
    }
}
