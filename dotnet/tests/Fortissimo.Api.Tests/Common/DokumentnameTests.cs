using Fortissimo.Api.Common;

namespace Fortissimo.Api.Tests.Common;

/// Portiert backend/src/common/dokumentname.spec.ts.
public class DokumentnameTests
{
    [Test]
    public void Nennt_Art_Nummer_Datum_und_Anlass()
    {
        var name = Dokumentname.DokumentDateiname("Rechnung", 9, "Hochzeit Meyer", new DateTime(2027, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.That(name, Is.EqualTo("Rechnung 9 - 2027-05-01 - Hochzeit Meyer.pdf"));
    }

    [Test]
    public void Entfernt_Pfadtrenner_aus_der_Bezeichnung()
    {
        var name = Dokumentname.DokumentDateiname("Spielauftrag", 3, "Umzug 1/2 Nord", new DateTime(2027, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.That(name, Is.EqualTo("Spielauftrag 3 - 2027-05-01 - Umzug 1 2 Nord.pdf"));
    }
}
