using System.Text.Json;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Vertrag, an dem beide Seiten haengen: Wenn die Oberflaeche anders serialisiert als
/// die API, faellt das erst im Betrieb auf.
public class JsonVertragTests
{
    [Test]
    public void Eigenschaften_gehen_in_KleinGross_ueber_die_Leitung()
    {
        var json = JsonSerializer.Serialize(new MeinKindDto(7, "Lina"), JsonVertrag.Optionen);
        Assert.That(json, Is.EqualTo("""{"id":7,"name":"Lina"}"""));
    }

    /// Ein nicht gesetztes Feld<T> darf nicht als null hinausgehen - sonst loescht ein PATCH
    /// jede Spalte, die der Benutzer gar nicht angefasst hat.
    [Test]
    public void Ein_nicht_gesetztes_Feld_wird_nicht_geschrieben()
    {
        var json = JsonSerializer.Serialize(new UpdateProfilDto { Ort = Feld<string>.Mit("Bremen") }, JsonVertrag.Optionen);
        Assert.That(json, Is.EqualTo("""{"ort":"Bremen"}"""));
    }

    /// Und ein ausdruecklich auf null gesetztes Feld muss als null hinausgehen: Genau so
    /// leert das Profilformular die Strasse.
    [Test]
    public void Ein_auf_null_gesetztes_Feld_wird_als_null_geschrieben()
    {
        var json = JsonSerializer.Serialize(new UpdateProfilDto { Strasse = Feld<string>.Mit(null) }, JsonVertrag.Optionen);
        Assert.That(json, Is.EqualTo("""{"strasse":null}"""));
    }

    [Test]
    public void Ein_unbekanntes_Feld_in_der_Antwort_faellt_auf()
    {
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<MeinKindDto>("""{"id":7,"name":"Lina","alter":9}""", JsonVertrag.Optionen));
    }
}
