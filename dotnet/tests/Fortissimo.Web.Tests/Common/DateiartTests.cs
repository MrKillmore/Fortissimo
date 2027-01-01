using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// ACHTUNG: Die Testmethode darf NICHT `Dateiarten` heissen - der Name gehoert der
/// statischen Klasse, und C# meldet dann CS0119 ("ist Methode und im angegebenen Kontext
/// nicht gueltig"). Beim Schreiben des Teilplans gesehen.
public class DateiartTests
{
    [TestCase("rechnung.pdf", ExpectedResult = Dateiart.Pdf)]
    [TestCase("Rechnung.PDF", ExpectedResult = Dateiart.Pdf, TestName = "Grossschreibung zaehlt nicht")]
    [TestCase("marsch.mp3", ExpectedResult = Dateiart.Audio)]
    [TestCase("marsch.FLAC", ExpectedResult = Dateiart.Audio)]
    [TestCase("umzug.mov", ExpectedResult = Dateiart.Video)]
    [TestCase("umzug.MKV", ExpectedResult = Dateiart.Video)]
    [TestCase("noten.musicxml", ExpectedResult = Dateiart.Sonstige)]
    [TestCase("Wegweiser D1-D2-D3.docx", ExpectedResult = Dateiart.Sonstige)]
    [TestCase("Probe 2.1 vom 3.4.mp3", ExpectedResult = Dateiart.Audio, TestName = "Mehrere Punkte - die letzte Endung zaehlt")]
    [TestCase("liesmich", ExpectedResult = Dateiart.Sonstige, TestName = "Ohne Punkt gibt es keine Endung")]
    /// Die BEWUSSTE Abweichung von der Vorlage (Befund B9): Dort nimmt `split('.').pop()`
    /// den ganzen Namen als Endung, eine Datei namens `mp3` waere also `audio`. Hier hat
    /// ein Name ohne Punkt keine Endung - und das ist die richtigere Antwort. Der Fall
    /// `("liesmich", Sonstige)` darueber deckt ihn NICHT ab: "liesmich" steht in keiner der
    /// beiden Mengen, der Testfall bliebe auch bei der Vorlagenregel gruen.
    [TestCase("mp3", ExpectedResult = Dateiart.Sonstige, TestName = "Ein Name ohne Punkt ist keine Endung, auch wenn er wie eine aussieht")]
    [TestCase("PDF", ExpectedResult = Dateiart.Sonstige, TestName = "Auch nicht in Grossbuchstaben")]
    [TestCase("", ExpectedResult = Dateiart.Sonstige, TestName = "Leerer Name ist sonstige")]
    [TestCase(".pdf", ExpectedResult = Dateiart.Pdf, TestName = "Nur eine Endung ist eine Endung")]
    public Dateiart Die_Endung_bestimmt_die_Art(string dateiname) => Dateiarten.Aus(dateiname);

    /// Der MIME-Typ geht VOR der Endung - er ist die verlaessliche Angabe. Er wird beim
    /// Hochladen ermittelt und danach nicht mehr angefasst, waehrend der Dateiname frei
    /// editierbar ist.
    ///
    /// Der zweite Fall ist der gemeldete Fehler: Eine PDF-Datei in "Spielauftrag
    /// unterschrieben" umbenannt hat keine Endung mehr, in der Datenbank steht aber sauber
    /// `application/pdf`. Vorher gab es dafuer keinen Anzeigen-Knopf.
    [TestCase("beliebig.txt", "application/pdf", ExpectedResult = Dateiart.Pdf, TestName = "MIME-Typ schlaegt die Endung")]
    [TestCase("Spielauftrag unterschrieben", "application/pdf", ExpectedResult = Dateiart.Pdf, TestName = "Umbenannt ohne Endung - der MIME-Typ traegt")]
    [TestCase("marsch", "audio/mpeg", ExpectedResult = Dateiart.Audio)]
    [TestCase("umzug", "video/mp4", ExpectedResult = Dateiart.Video)]
    [TestCase("text", "text/plain; charset=utf-8", ExpectedResult = Dateiart.Sonstige, TestName = "Zusatz hinter dem Semikolon stoert nicht")]
    [TestCase("rechnung", "APPLICATION/PDF", ExpectedResult = Dateiart.Pdf, TestName = "Grossschreibung zaehlt auch hier nicht")]
    public Dateiart Der_MimeTyp_geht_vor(string dateiname, string mimeTyp) =>
        Dateiarten.Aus(dateiname, mimeTyp);

    /// Sagt der MIME-Typ nichts, rettet die Endung. Das ist kein erfundener Fall: Im
    /// Bestand stehen vier Dateien auf `application/octet-stream`.
    [TestCase("marsch.mp3", "application/octet-stream", ExpectedResult = Dateiart.Audio)]
    [TestCase("rechnung.pdf", "application/octet-stream", ExpectedResult = Dateiart.Pdf)]
    [TestCase("rechnung.pdf", "", ExpectedResult = Dateiart.Pdf, TestName = "Leerer MIME-Typ faellt auf die Endung zurueck")]
    [TestCase("rechnung.pdf", null, ExpectedResult = Dateiart.Pdf, TestName = "Kein MIME-Typ faellt auf die Endung zurueck")]
    [TestCase("liesmich", "application/octet-stream", ExpectedResult = Dateiart.Sonstige, TestName = "Beide sagen nichts")]
    public Dateiart Ohne_brauchbaren_MimeTyp_rettet_die_Endung(string dateiname, string? mimeTyp) =>
        Dateiarten.Aus(dateiname, mimeTyp);

    /// Bilder kann der Browser von sich aus darstellen - sie gehoerten von Anfang an in die
    /// Vorschau und fehlten schlicht (vom Nutzer am 2026-09-17 gemeldet: logo.gif bekam
    /// keinen Anzeigen-Knopf).
    [TestCase("logo.gif", null, ExpectedResult = Dateiart.Bild)]
    [TestCase("logo", "image/gif", ExpectedResult = Dateiart.Bild)]
    [TestCase("foto.JPG", null, ExpectedResult = Dateiart.Bild)]
    [TestCase("plan.png", null, ExpectedResult = Dateiart.Bild)]
    [TestCase("plan.webp", null, ExpectedResult = Dateiart.Bild)]
    [TestCase("wappen.svg", null, ExpectedResult = Dateiart.Bild)]
    [TestCase("foto", "image/jpeg", ExpectedResult = Dateiart.Bild)]
    [TestCase("noten.musicxml", null, ExpectedResult = Dateiart.Sonstige, TestName = "Kein Bild bleibt kein Bild")]
    public Dateiart Bilder_werden_erkannt(string dateiname, string? mimeTyp) =>
        Dateiarten.Aus(dateiname, mimeTyp);
}
