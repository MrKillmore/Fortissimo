namespace Fortissimo.Web.Common;

/// Welcher der beiden Kundenvorgaenge verschickt wird. Enum statt Zeichenkette, damit
/// sich kein Tippfehler in eine Adresse verirrt; die Uebersetzung in das Pfadstueck steht
/// an genau einer Stelle (`Api.Pfad`).
public enum Kundenpostart
{
    Spielauftrag,
    Rechnung,
}
