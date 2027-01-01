using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Beschreibt einen registrierten Lauf mit den Angaben, die er über sich selbst macht.
/// </summary>
/// <param name="Aufgabe">Der Typ des Laufs.</param>
/// <param name="Schluessel">Die stabile Kennung.</param>
/// <param name="Bezeichnung">Der Anzeigename.</param>
/// <param name="Beschreibung">Der Satz dazu, was der Lauf tut.</param>
/// <param name="StandardAktiv">Ob der Lauf ohne Einstellung läuft.</param>
/// <param name="StandardTakt">Der Takt ohne Einstellung.</param>
/// <param name="Optionen">Die Einstellungen, die der Lauf anbietet.</param>
public sealed record ZeitplanRegistrierung(
    Type Aufgabe, string Schluessel, string Bezeichnung, string Beschreibung, bool StandardAktiv, Takt StandardTakt,
    IReadOnlyList<LaufOption> Optionen)
{
    /// <summary>Liest die Selbstbeschreibung eines Laufs.</summary>
    /// <typeparam name="T">Der Typ des Laufs.</typeparam>
    /// <returns>Die Registrierung mit allen Angaben, die der Lauf über sich selbst macht.</returns>
    public static ZeitplanRegistrierung Von<T>() where T : IZeitplanAufgabe =>
        new(typeof(T), T.Schluessel, T.Bezeichnung, T.Beschreibung, T.StandardAktiv, T.StandardTakt, T.Optionen);
}

/// <summary>
/// Bietet die Registrierung zeitgesteuerter Läufe im Dienstcontainer.
/// </summary>
public static class ZeitplanEinrichtung
{
    /// <summary>Registriert einen Lauf samt seiner Selbstbeschreibung.</summary>
    /// <typeparam name="T">Der Typ des Laufs.</typeparam>
    /// <param name="s">Die Dienstsammlung.</param>
    /// <returns>Dieselbe Dienstsammlung, zum Verketten.</returns>
    /// <exception cref="ArgumentException">Der Standardtakt oder eine Option ist ungültig oder der Schlüssel ist schon vergeben.</exception>
    public static IServiceCollection AddZeitplanAufgabe<T>(this IServiceCollection s) where T : class, IZeitplanAufgabe
    {
        // Wirft sofort bei einem ungueltigen Standard - vor jeder Registrierung, nicht erst
        // beim ersten Lauf in ZeitplanDienst (siehe IZeitplanAufgabe fuer die Begruendung).
        if (TaktPruefung.Fehler(T.StandardTakt) is { } fehler)
            throw new ArgumentException($"Ungültiger Standardtakt für {T.Schluessel}: {fehler}");
        if (OptionenFehler(T.Optionen) is { } optionenFehler)
            throw new ArgumentException($"Ungültige Einstellungen für {T.Schluessel}: {optionenFehler}");
        if (s.Any(d => d.ServiceType == typeof(ZeitplanRegistrierung)
                       && d.ImplementationInstance is ZeitplanRegistrierung r && r.Schluessel == T.Schluessel))
            throw new ArgumentException($"Der Schlüssel {T.Schluessel} ist schon vergeben.");

        s.AddScoped<T>();
        s.AddSingleton(ZeitplanRegistrierung.Von<T>());
        return s;
    }

    /// <summary>Prüft die Einstellungen eines Laufs auf gültige Vorgaben und auf Vergleiche mit unbekannten Einstellungen.</summary>
    /// <param name="optionen">Die Einstellungen des Laufs.</param>
    /// <returns>Der Hinweis auf den ersten Fehler oder <see langword="null"/>, wenn alles in Ordnung ist.</returns>
    private static string? OptionenFehler(IReadOnlyList<LaufOption> optionen)
    {
        if (optionen.GroupBy(o => o.Schluessel).Any(g => g.Count() > 1)) return "Eine Kennung kommt doppelt vor.";
        if (optionen.Any(o => o.MussGroesserSeinAls is { } andere && optionen.All(x => x.Schluessel != andere)))
            return "Ein Vergleich verweist auf eine Einstellung, die es nicht gibt.";
        // Die Vorgaben selbst müssen gültig sein, sonst käme der Fehler erst, wenn jemand speichert.
        return LaufOptionPruefung.Fehler(optionen, new Dictionary<string, int>());
    }
}
