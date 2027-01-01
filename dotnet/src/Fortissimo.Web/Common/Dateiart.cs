namespace Fortissimo.Web.Common;

/// Wie eine Datei geoeffnet werden kann.
public enum Dateiart { Pdf, Audio, Video, Bild, Sonstige }

public static class Dateiarten
{
    private static readonly HashSet<string> Audio =
        ["mp3", "wav", "ogg", "m4a", "aac", "flac", "wma", "opus"];

    private static readonly HashSet<string> Video = ["mp4", "webm", "mov", "m4v", "avi", "mkv"];

    /// Was ein Browser von sich aus in einem `<img>` darstellt.
    ///
    /// `svg` ist bewusst dabei: Eine SVG-Datei kann zwar Skripte enthalten, im `<img>`
    /// fuehrt der Browser sie aber NICHT aus. Wer die Vorschau spaeter auf `<object>`,
    /// `<iframe>` oder eingebettetes Markup umstellt, hebt diesen Schutz auf - dann gehoert
    /// `svg` hier heraus.
    private static readonly HashSet<string> Bild =
        ["png", "jpg", "jpeg", "gif", "webp", "bmp", "svg", "avif"];

    /// Bestimmt, wie die Datei geoeffnet werden kann - **zuerst aus dem MIME-Typ**, und nur
    /// wenn der nichts hergibt, aus der Dateiendung.
    ///
    /// Diese Reihenfolge ist der Kern: Der Dateiname ist frei editierbar, der MIME-Typ wird
    /// beim Hochladen ermittelt und danach nicht mehr angefasst. Wer eine PDF-Datei in
    /// "Spielauftrag unterschrieben" umbenennt, nimmt ihr die Endung - und mit der alten
    /// Fassung, die nur auf die Endung sah, verschwand der Anzeigen-Knopf, obwohl in der
    /// Datenbank sauber `application/pdf` stand (vom Nutzer am 2026-09-17 gemeldet).
    ///
    /// Die Endung bleibt als Rueckfall, weil der MIME-Typ nicht immer trägt: Im Bestand
    /// stehen vier Dateien auf `application/octet-stream` - dort sagt er nichts, und nur
    /// die Endung rettet den Fall. Beide zusammen decken beide Richtungen ab.
    public static Dateiart Aus(string dateiname, string? mimeType = null)
    {
        var ausMime = AusMimeTyp(mimeType);
        return ausMime != Dateiart.Sonstige ? ausMime : AusEndung(dateiname);
    }

    /// `application/pdf`, `audio/…`, `video/…`. Der Untertyp interessiert nicht: Ob
    /// `audio/mpeg` oder `audio/mp4` - abgespielt wird beides im selben Fenster.
    ///
    /// `application/octet-stream` heisst "unbekannt" und faellt deshalb durch, nicht etwa
    /// auf eine Art. Verglichen wird ohne Ruecksicht auf Gross- und Kleinschreibung und ohne
    /// einen etwaigen Zusatz hinter dem Semikolon (`text/plain; charset=utf-8`).
    private static Dateiart AusMimeTyp(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType)) return Dateiart.Sonstige;
        var typ = mimeType.Split(';')[0].Trim().ToLowerInvariant();
        if (typ == "application/pdf") return Dateiart.Pdf;
        if (typ.StartsWith("audio/", StringComparison.Ordinal)) return Dateiart.Audio;
        if (typ.StartsWith("video/", StringComparison.Ordinal)) return Dateiart.Video;
        if (typ.StartsWith("image/", StringComparison.Ordinal)) return Dateiart.Bild;
        return Dateiart.Sonstige;
    }

    /// `ToLowerInvariant`, nicht `ToLower`: Unter einer tuerkischen Kultur wird aus dem
    /// grossen I ein punktloses ı, und "MOV.MP4" waere dann keine Videodatei mehr. Die
    /// Endungen sind ASCII-Bezeichner, keine Sprache.
    ///
    /// Ohne Punkt im Namen gibt es keine Endung: Eine Datei, die buchstaeblich `mp3`,
    /// `mp4` oder `pdf` heisst, ist `Sonstige`.
    private static Dateiart AusEndung(string dateiname)
    {
        var teile = dateiname.Split('.');
        var endung = teile.Length < 2 ? "" : teile[^1].ToLowerInvariant();
        if (endung == "pdf") return Dateiart.Pdf;
        if (Audio.Contains(endung)) return Dateiart.Audio;
        if (Video.Contains(endung)) return Dateiart.Video;
        if (Bild.Contains(endung)) return Dateiart.Bild;
        return Dateiart.Sonstige;
    }
}
