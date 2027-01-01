using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Ein Lauf nur für Tests, dessen Verhalten der Test vorgibt. Der Zustand ist statisch, weil jeder Lauf
/// seinen eigenen Scope und damit seine eigene Instanz bekommt; Tests setzen ihn in <c>SetUp</c> zurück.
/// </summary>
public sealed class TestAufgabe : IZeitplanAufgabe
{
    /// <summary>Gets or sets, wie oft der Lauf ausgeführt wurde.</summary>
    public static int Laeufe;

    /// <summary>Gets or sets die Ausnahme, die der nächste Lauf wirft.</summary>
    public static Exception? Wirft;

    /// <summary>Gets or sets die Aufgabe, auf die der Lauf wartet, bevor er endet; damit lässt sich ein laufender Lauf festhalten.</summary>
    public static TaskCompletionSource? Haelt;

    /// <summary>Gets or sets das Ergebnis eines gelungenen Laufs.</summary>
    public static LaufErgebnis Ergebnis = LaufErgebnis.Ok("fertig");

    /// <summary>Setzt den statischen Zustand zurück.</summary>
    public static void Zuruecksetzen()
    {
        Laeufe = 0;
        Wirft = null;
        Haelt = null;
        Ergebnis = LaufErgebnis.Ok("fertig");
    }

    /// <inheritdoc/>
    public static string Schluessel => "test-lauf";

    /// <inheritdoc/>
    public static string Bezeichnung => "Testlauf";

    /// <inheritdoc/>
    public static string Beschreibung => "Nur für Tests.";

    /// <inheritdoc/>
    public static bool StandardAktiv => true;

    /// <inheritdoc/>
    public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(7, 0));

    /// <inheritdoc/>
    public static IReadOnlyList<LaufOption> Optionen { get; } =
    [
        new("zahl", "Eine Zahl", "Eine Zahl zwischen 1 und 10.", LaufOptionArt.ZAHL, "Stück", 5, 1, 10),
        new("schalter", "Ein Schalter", "An oder aus.", LaufOptionArt.SCHALTER, null, 1, 0, 1),
    ];

    /// <inheritdoc/>
    public async Task<LaufErgebnis> Ausfuehren(CancellationToken ct)
    {
        Interlocked.Increment(ref Laeufe);
        if (Haelt is { } haelt) await haelt.Task.WaitAsync(ct);
        if (Wirft is { } fehler) throw fehler;
        return Ergebnis;
    }
}
