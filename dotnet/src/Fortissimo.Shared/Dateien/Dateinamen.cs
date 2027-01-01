namespace Fortissimo.Shared.Dateien;

/// Der Name, unter dem eine Datei beim Herunterladen ankommt.
public static class Dateinamen
{
    /// MIME-Typ zu Endung. Bewusst kurz gehalten: Hier stehen die Typen, die im Bestand
    /// wirklich vorkommen, plus die naechstliegenden Bildformate. Was fehlt, fuehrt nicht zu
    /// einer falschen Endung, sondern zu gar keiner - das ist die richtige Antwort auf
    /// "unbekannt".
    private static readonly Dictionary<string, string> Endungen = new(StringComparer.Ordinal)
    {
        ["application/pdf"] = "pdf",
        ["audio/mpeg"] = "mp3",
        ["audio/mp4"] = "m4a",
        ["audio/wav"] = "wav",
        ["audio/x-wav"] = "wav",
        ["audio/ogg"] = "ogg",
        ["audio/flac"] = "flac",
        ["video/mp4"] = "mp4",
        ["video/webm"] = "webm",
        ["video/quicktime"] = "mov",
        ["video/x-flv"] = "flv",
        ["image/gif"] = "gif",
        ["image/png"] = "png",
        ["image/jpeg"] = "jpg",
    };

    /// Haengt die zum MIME-Typ passende Endung an, wenn der Name keine hat.
    ///
    /// Grund: Der Anzeigename ist frei editierbar. Wer eine PDF-Datei in "Spielauftrag
    /// unterschrieben" umbenennt, nimmt ihr die Endung - und beim Herunterladen landet auf
    /// dem Rechner eine Datei, die das Betriebssystem keinem Programm mehr zuordnen kann.
    /// Der MIME-Typ steht daneben und weiss es (vom Nutzer am 2026-09-17 gemeldet).
    ///
    /// Angefasst wird nur, wo wirklich etwas fehlt: Hat der Name schon eine Endung, bleibt
    /// er unveraendert - auch eine ungewoehnliche. Ist der MIME-Typ unbekannt, bleibt er
    /// ebenfalls unveraendert; eine geratene Endung waere schlechter als keine.
    public static string ZumHerunterladen(string dateiname, string? mimeType)
    {
        if (HatEndung(dateiname)) return dateiname;
        if (string.IsNullOrWhiteSpace(mimeType)) return dateiname;

        var typ = mimeType.Split(';')[0].Trim().ToLowerInvariant();
        return Endungen.TryGetValue(typ, out var endung) ? $"{dateiname}.{endung}" : dateiname;
    }

    /// Eine Endung ist, was hinter dem letzten Punkt steht - sofern dort ueberhaupt etwas
    /// steht. "Probe 2.1 vom 3.4" hat damit die Endung "4"; das ist unschoen, aber der
    /// Name bleibt dann eben unangetastet, und das ist besser, als ihm eine zweite Endung
    /// anzuhaengen.
    private static bool HatEndung(string dateiname)
    {
        var punkt = dateiname.LastIndexOf('.');
        return punkt > 0 && punkt < dateiname.Length - 1;
    }
}
