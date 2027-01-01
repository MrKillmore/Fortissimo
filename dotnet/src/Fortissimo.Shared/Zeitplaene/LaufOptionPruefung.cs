namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Prüft, ob Werte für die Optionen eines Laufs eingetragen werden dürfen.
/// </summary>
public static class LaufOptionPruefung
{
    /// <summary>Prüft die Werte gegen die Beschreibung der Optionen.</summary>
    /// <param name="optionen">Die Optionen des Laufs.</param>
    /// <param name="werte">Die gewünschten Werte je Kennung; ein fehlender Wert gilt als die Vorgabe der Option.</param>
    /// <returns>Ein deutscher Satz zum ersten Fehler, oder <see langword="null"/>, wenn die Werte gültig sind.</returns>
    public static string? Fehler(IReadOnlyList<LaufOption> optionen, IReadOnlyDictionary<string, int> werte)
    {
        foreach (var kennung in werte.Keys)
            if (optionen.All(o => o.Schluessel != kennung)) return $"Die Einstellung „{kennung}“ gibt es nicht.";

        foreach (var option in optionen)
            if (werte.TryGetValue(option.Schluessel, out var wert) && BereichsFehler(option, wert) is { } bereich) return bereich;

        return optionen.Select(o => VergleichsFehler(o, optionen, werte)).FirstOrDefault(f => f is not null);
    }

    /// <summary>Prüft, ob ein Wert im erlaubten Bereich der Einstellung liegt.</summary>
    /// <param name="option">Die Einstellung.</param>
    /// <param name="wert">Der zu prüfende Wert.</param>
    /// <returns>Der Hinweis oder <see langword="null"/>, wenn der Wert passt.</returns>
    private static string? BereichsFehler(LaufOption option, int wert)
    {
        if (wert >= option.Minimum && wert <= option.Maximum) return null;
        return option.Art == LaufOptionArt.SCHALTER
            ? $"{option.Bezeichnung} muss an oder aus sein."
            : $"{option.Bezeichnung} muss zwischen {option.Minimum} und {option.Maximum} liegen.";
    }

    /// <summary>Prüft, ob eine Einstellung größer ist als die, mit der sie verglichen werden muss.</summary>
    /// <param name="option">Die Einstellung.</param>
    /// <param name="optionen">Alle Einstellungen des Laufs.</param>
    /// <param name="werte">Die gewünschten Werte je Kennung.</param>
    /// <returns>Der Hinweis oder <see langword="null"/>, wenn es keinen Vergleich gibt oder er stimmt.</returns>
    private static string? VergleichsFehler(LaufOption option, IReadOnlyList<LaufOption> optionen, IReadOnlyDictionary<string, int> werte)
    {
        if (option.MussGroesserSeinAls is not { } andere) return null;
        var gegenstueck = optionen.Single(o => o.Schluessel == andere);
        return Wirksam(option, werte) > Wirksam(gegenstueck, werte)
            ? null
            : $"{option.Bezeichnung} muss größer sein als {gegenstueck.Bezeichnung}.";
    }

    /// <summary>Liefert den gewünschten Wert einer Einstellung oder, wenn keiner genannt ist, ihre Vorgabe.</summary>
    /// <param name="option">Die Einstellung.</param>
    /// <param name="werte">Die gewünschten Werte je Kennung.</param>
    /// <returns>Der wirksame Wert.</returns>
    private static int Wirksam(LaufOption option, IReadOnlyDictionary<string, int> werte) =>
        werte.TryGetValue(option.Schluessel, out var wert) ? wert : option.Vorgabe;
}
