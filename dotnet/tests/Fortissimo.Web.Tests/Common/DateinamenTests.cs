using Fortissimo.Shared.Dateien;

namespace Fortissimo.Web.Tests.Common;

public class DateinamenTests
{
    /// Der gemeldete Fall: umbenannt, Endung weg, MIME-Typ weiss es trotzdem.
    [TestCase("Spielauftrag unterschrieben", "application/pdf", ExpectedResult = "Spielauftrag unterschrieben.pdf")]
    [TestCase("Marsch", "audio/mpeg", ExpectedResult = "Marsch.mp3")]
    [TestCase("Umzug", "video/mp4", ExpectedResult = "Umzug.mp4")]
    [TestCase("Logo", "image/gif", ExpectedResult = "Logo.gif")]
    [TestCase("Rechnung", "APPLICATION/PDF; charset=binary", ExpectedResult = "Rechnung.pdf",
        TestName = "Grossschreibung und Zusatz stoeren nicht")]
    public string Ohne_Endung_kommt_sie_aus_dem_MimeTyp(string name, string mimeTyp) =>
        Dateinamen.ZumHerunterladen(name, mimeTyp);

    /// Angefasst wird nur, wo wirklich etwas fehlt.
    [TestCase("rechnung.pdf", "application/pdf", ExpectedResult = "rechnung.pdf")]
    [TestCase("marsch.mp3", "application/pdf", ExpectedResult = "marsch.mp3",
        TestName = "Vorhandene Endung bleibt, auch wenn sie nicht zum MIME-Typ passt")]
    [TestCase("liesmich", "application/octet-stream", ExpectedResult = "liesmich",
        TestName = "Unbekannter MIME-Typ - lieber keine Endung als eine geratene")]
    [TestCase("liesmich", "", ExpectedResult = "liesmich")]
    [TestCase("liesmich", null, ExpectedResult = "liesmich")]
    [TestCase("Probe 2.1 vom 3.4", "audio/mpeg", ExpectedResult = "Probe 2.1 vom 3.4",
        TestName = "Punkt im Namen gilt als Endung - Name bleibt unangetastet")]
    [TestCase("archiv.", "application/pdf", ExpectedResult = "archiv..pdf",
        TestName = "Punkt am Ende ist keine Endung")]
    public string Sonst_bleibt_der_Name_unveraendert(string name, string? mimeTyp) =>
        Dateinamen.ZumHerunterladen(name, mimeTyp);
}
