using System.Text.RegularExpressions;
using Fortissimo.Data.Entitaeten;

namespace Fortissimo.Api.Common;

/// Erzeugt einen Kalendereintrag im ICS-Format (RFC 5545), den iPhone, Android und
/// Outlook gleichermassen verstehen.
///
/// Von Hand statt ueber eine Bibliothek: Das Format ist hier ueberschaubar, und die
/// heiklen Stellen - Maskierung und CRLF - sind so sichtbar und getestet, statt in
/// einer weiteren Abhaengigkeit zu verschwinden.
///
/// Liegt in Common, weil `mein/` (Download "In den Kalender uebernehmen") und
/// `erinnerungen/` (Anhang der Erinnerungsmail) dieselbe Maskierungs- und Zeitzonenlogik
/// brauchen - eine zweite Kopie verdoppelte nur das Risiko.
///
/// Nimmt bewusst die EF-Entitaet statt eines eigenen DTOs entgegen: Beide Aufrufer haben
/// den Termin ohnehin schon als geladene Entitaet in der Hand - ein DTO braeuchte an beiden
/// Stellen ein zusaetzliches Mapping, ohne dass Common dadurch unabhaengiger von der
/// Datenschicht wuerde (JsonEinstellungen &amp; Co. in diesem Ordner kennen Fortissimo.Data
/// ebenfalls schon).
public static partial class Kalender
{
    [GeneratedRegex(@"^(\d{1,2}):(\d{2})$")]
    private static partial Regex UhrzeitMuster();

    /// Maskiert die Zeichen, die im ICS-Format Sonderbedeutung haben. Reihenfolge ist
    /// wesentlich: der Backslash zuerst, sonst wuerden die gerade eingefuegten
    /// Maskierungen noch einmal maskiert.
    private static string Maskiere(string text) => text
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    private static string Zweistellig(int n) => n.ToString("D2");

    /// Das Kalenderdatum des Termins, unabhaengig von der Zeitzone des Servers - der
    /// Wert steht als UTC-Mitternacht in der DB (ZeitstempelKonvention), die
    /// Kalenderfelder selbst sind also bereits die richtigen.
    private static string Datumsteil(DateTime datum) =>
        $"{datum.Year:D4}{Zweistellig(datum.Month)}{Zweistellig(datum.Day)}";

    /// "09:30" -&gt; "093000"; alles Unpassende ergibt null.
    private static string? Zeitteil(string? uhrzeit)
    {
        if (string.IsNullOrEmpty(uhrzeit)) return null;
        var treffer = UhrzeitMuster().Match(uhrzeit.Trim());
        if (!treffer.Success) return null;

        var stunde = int.Parse(treffer.Groups[1].Value);
        var minute = int.Parse(treffer.Groups[2].Value);
        if (stunde > 23 || minute > 59) return null;

        return $"{Zweistellig(stunde)}{Zweistellig(minute)}00";
    }

    public static string ErzeugeIcs(Termin termin, string vereinsname)
    {
        var tag = Datumsteil(termin.Datum);

        // Fuer die Musiker beginnt der Termin am Treffpunkt, nicht beim Auftritt - dorthin
        // muessen sie zuerst. Ohne beides wird es ein Ganztagestermin.
        var beginn = Zeitteil(termin.TreffpunktUhrzeit) ?? Zeitteil(termin.AuftrittsortUhrzeit);

        var zeilen = new List<string>
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            $"PRODID:-//{Maskiere(vereinsname)}//Fortissimo//DE",
            "CALSCALE:GREGORIAN",
            "BEGIN:VEVENT",
            // Stabil je Termin: ein zweiter Import aktualisiert den Eintrag, statt ihn zu verdoppeln.
            $"UID:termin-{termin.Id}@fortissimo",
            $"SUMMARY:{Maskiere(termin.Bezeichnung)}",
        };

        if (beginn is not null)
        {
            zeilen.Add($"DTSTART;TZID=Europe/Berlin:{tag}T{beginn}");
            if (termin.DauerGesamtMinuten is > 0)
                zeilen.Add($"DURATION:PT{termin.DauerGesamtMinuten}M");
        }
        else
        {
            zeilen.Add($"DTSTART;VALUE=DATE:{tag}");
        }

        if (termin.Auftrittsort is not null) zeilen.Add($"LOCATION:{Maskiere(termin.Auftrittsort)}");

        var hinweise = new List<string>();
        if (termin.Treffpunkt is not null)
            hinweise.Add($"Treffpunkt: {termin.Treffpunkt}{(termin.TreffpunktUhrzeit is not null ? $", {termin.TreffpunktUhrzeit} Uhr" : "")}");
        if (termin.Auftrittsort is not null)
            hinweise.Add($"Auftritt: {termin.Auftrittsort}{(termin.AuftrittsortUhrzeit is not null ? $", {termin.AuftrittsortUhrzeit} Uhr" : "")}");
        if (hinweise.Count > 0) zeilen.Add($"DESCRIPTION:{Maskiere(string.Join('\n', hinweise))}");

        zeilen.Add("END:VEVENT");
        zeilen.Add("END:VCALENDAR");

        // CRLF ist im Standard vorgeschrieben; mit blossem \n lehnen manche Kalender die Datei ab.
        return string.Join("\r\n", zeilen) + "\r\n";
    }
}
