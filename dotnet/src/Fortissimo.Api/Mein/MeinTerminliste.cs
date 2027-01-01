using System.Globalization;
using Fortissimo.Shared;
using Fortissimo.Shared.Mein;

namespace Fortissimo.Api.Mein;

/// <summary>
/// Bildet aus den eigenen Terminen eines Mitglieds die Spalten und Zeilen der druckbaren
/// Terminliste.
/// </summary>
/// <remarks>
/// Eine reine Funktion ohne Datenbankzugriff. Die Liste entsteht auf dem Server aus den
/// eigenen Terminen und wird nicht vom Browser angeliefert: Der allgemeine Listendruck
/// (<c>POST pdf/liste</c>) nimmt beliebige Inhalte entgegen und bleibt deshalb der Verwaltung
/// vorbehalten – ein Mitglied könnte sonst beliebige Texte auf dem Briefkopf des Vereins
/// drucken lassen.
/// </remarks>
public static class MeinTerminliste
{
    /// <summary>Die Überschrift der gedruckten Liste.</summary>
    public const string Titel = "Meine Termine";

    private const string DatumSpalte = "Datum";
    private const string TerminSpalte = "Termin";
    private const string ArtSpalte = "Art";
    private const string TreffpunktSpalte = "Treffpunkt";
    private const string AuftrittSpalte = "Auftritt";
    private const string AntwortSpalte = "Antwort";
    private const string FuerSpalte = "Für";

    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Erzeugt die Spaltenköpfe.</summary>
    /// <param name="termine">Die eigenen Termine des Mitglieds.</param>
    /// <returns>
    /// Die Spaltenköpfe; die Spalte „Für“ steht nur darin, wenn mindestens ein Termin für ein Kind gilt.
    /// </returns>
    public static List<string> Spalten(IReadOnlyList<MeinTerminDto> termine)
    {
        List<string> spalten = [DatumSpalte, TerminSpalte, ArtSpalte, TreffpunktSpalte, AuftrittSpalte, AntwortSpalte];
        if (HatKinder(termine)) spalten.Insert(1, FuerSpalte);
        return spalten;
    }

    /// <summary>Erzeugt die Zeilen in der Reihenfolge der übergebenen Termine.</summary>
    /// <param name="termine">Die eigenen Termine des Mitglieds.</param>
    /// <returns>Eine Zeile je Termin, passend zu <see cref="Spalten"/>.</returns>
    public static List<List<string>> Zeilen(IReadOnlyList<MeinTerminDto> termine)
    {
        var mitFuer = HatKinder(termine);
        return [.. termine.Select(t => Zeile(t, mitFuer))];
    }

    private static bool HatKinder(IReadOnlyList<MeinTerminDto> termine) => termine.Any(t => t.FuerName is not null);

    private static List<string> Zeile(MeinTerminDto eintrag, bool mitFuer)
    {
        var termin = eintrag.Termin;
        List<string> zeile =
        [
            termin.Datum.ToString("ddd, dd.MM.yyyy", De),
            termin.Bezeichnung,
            termin.Terminart,
            OrtMitUhrzeit(termin.Treffpunkt, termin.TreffpunktUhrzeit),
            OrtMitUhrzeit(termin.Auftrittsort, termin.AuftrittsortUhrzeit),
            Antwort(eintrag.Status),
        ];
        if (mitFuer) zeile.Insert(1, eintrag.FuerName ?? "");
        return zeile;
    }

    private static string OrtMitUhrzeit(string? ort, string? uhrzeit)
    {
        if (string.IsNullOrWhiteSpace(ort)) return string.IsNullOrWhiteSpace(uhrzeit) ? "" : uhrzeit;
        return string.IsNullOrWhiteSpace(uhrzeit) ? ort : $"{uhrzeit} Uhr, {ort}";
    }

    private static string Antwort(ZusageStatus status) => status switch
    {
        ZusageStatus.ZUGESAGT => "Zugesagt",
        ZusageStatus.ABGESAGT => "Abgesagt",
        _ => "Offen",
    };
}
