using Fortissimo.Api.Version;

namespace Fortissimo.Api.Tests.Version;

/// <summary>
/// Prüft, wann ein Benutzer auf „Was ist neu“ hingewiesen wird: genau dann, wenn sich die Version von der zuletzt gesehenen unterscheidet.
/// </summary>
public class NeuigkeitenTests
{
    /// <summary>Wer es noch nie gesehen hat oder bei einer anderen Version war, bekommt den Hinweis.</summary>
    [TestCase(null, "4.1.0")]
    [TestCase("4.0.13", "4.1.0")]
    [TestCase("4.2.0", "4.1.0")]
    public void Eine_andere_Version_loest_den_Hinweis_aus(string? gesehen, string aktuell) =>
        Assert.That(Neuigkeiten.Zeigen(gesehen, aktuell), Is.True);

    /// <summary>Dieselbe Version, oder eine unbekannte, bleibt still.</summary>
    [TestCase("4.1.0", "4.1.0")]
    [TestCase(null, "unbekannt")]
    public void Dieselbe_oder_unbekannte_Version_bleibt_still(string? gesehen, string aktuell) =>
        Assert.That(Neuigkeiten.Zeigen(gesehen, aktuell), Is.False);
}
