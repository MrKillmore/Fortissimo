namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Beschreibt einen zeitgesteuerten Lauf mit seinem wirksamen Stand, wie die Liste in der Verwaltung ihn zeigt.
/// </summary>
/// <param name="Schluessel">Die stabile Kennung des Laufs.</param>
/// <param name="Bezeichnung">Der Anzeigename.</param>
/// <param name="Beschreibung">Ein Satz dazu, was der Lauf tut.</param>
/// <param name="Aktiv">Ob der Lauf zu seinen Zeiten ausgeführt wird.</param>
/// <param name="Takt">Der wirksame Takt.</param>
/// <param name="Satz">Der Takt als Satz in normaler Sprache.</param>
/// <param name="IstStandard">Ob weder Schalter noch Takt noch eine Einstellung des Laufs gegenüber der Vorgabe geändert wurden.</param>
/// <param name="NaechsterLauf">Der nächste Lauf in UTC, oder <see langword="null"/>, wenn der Lauf ausgeschaltet ist.</param>
/// <param name="LetzterLauf">Der Zeitpunkt des letzten Laufs in UTC, oder <see langword="null"/>, wenn er noch nie lief.</param>
/// <param name="LetzterLaufErfolgreich">Ob der letzte Lauf gelang.</param>
/// <param name="LetzteMeldung">Die Meldung des letzten Laufs.</param>
/// <param name="Laeuft">Ob der Lauf gerade ausgeführt wird.</param>
/// <param name="Optionen">Die Einstellungen des Laufs mit ihrem wirksamen Wert; leer, wenn der Lauf keine anbietet.</param>
public sealed record ZeitplanAufgabeDto(
    string Schluessel, string Bezeichnung, string Beschreibung, bool Aktiv, Takt Takt, string Satz, bool IstStandard,
    DateTime? NaechsterLauf, DateTime? LetzterLauf, bool? LetzterLaufErfolgreich, string? LetzteMeldung, bool Laeuft,
    IReadOnlyList<ZeitplanOptionDto> Optionen);

/// <summary>
/// Eine Einstellung eines Laufs mit ihrem wirksamen Wert.
/// </summary>
/// <param name="Option">Die Beschreibung der Einstellung.</param>
/// <param name="Wert">Der wirksame Wert.</param>
/// <param name="IstStandard">Ob der Wert die Vorgabe ist.</param>
public sealed record ZeitplanOptionDto(LaufOption Option, int Wert, bool IstStandard);

/// <summary>
/// Der gewünschte Wert einer Einstellung in einer Änderung.
/// </summary>
/// <param name="Schluessel">Die Kennung der Einstellung.</param>
/// <param name="Wert">Der gewünschte Wert.</param>
public sealed record ZeitplanOptionWertDto(string Schluessel, int Wert);

/// <summary>
/// Der Rumpf einer Änderung an einem Lauf.
/// </summary>
/// <param name="Aktiv">Ob der Lauf zu seinen Zeiten ausgeführt werden soll.</param>
/// <param name="Takt">Der gewünschte Takt.</param>
/// <param name="Optionen">Die gewünschten Werte der Einstellungen; <see langword="null"/> lässt die gespeicherten unverändert.</param>
public sealed record UpdateZeitplanDto(bool Aktiv, Takt Takt, IReadOnlyList<ZeitplanOptionWertDto>? Optionen = null);

/// <summary>
/// Das Ergebnis eines einzelnen Laufs.
/// </summary>
/// <param name="Erfolg">Ob der Lauf gelang.</param>
/// <param name="Meldung">Ein Satz zum Ergebnis.</param>
public sealed record LaufErgebnisDto(bool Erfolg, string Meldung);
