using Fortissimo.Shared;

namespace Fortissimo.Api.Common;

/// Die Berechtigungsstufen des Systems - an einer Stelle, lesbar.
///
/// Bis v3.1.30 stand die Aufzaehlung 30-mal woertlich in den Controllern
/// (`Roles = Rollen.Verwaltend`). Gegen
/// Tippfehler war das schon abgesichert - `nameof` statt Zeichenkette, ein umbenannter
/// Enum-Wert bricht beim Uebersetzen. Was es NICHT abfing: dass an einem neuen Controller
/// jemand `VERWALTUNG` vergisst oder `MITGLIED` dazuschreibt. Aus 30 Entscheidungsstellen
/// werden damit zwei (Befund B3).
///
/// Warum Konstanten und nicht benannte Policies: `Roles=` braucht eine
/// Uebersetzungszeit-Konstante, und genau das sind diese Felder. Eine Policy waere zur
/// Laufzeit registriert - mehr Beweglichkeit, als hier gebraucht wird, und ein
/// Namensdreher faellt dann erst beim Aufruf auf statt beim Uebersetzen.
///
/// Das Rechtemodell ist modulweise: keine feingranularen Rechte innerhalb eines Moduls.
/// Wer eine dritte Stufe braucht, legt sie hier an - nicht am Controller.
public static class Rollen
{
    /// Die Verwaltung des Vereins: alles unter /verwaltung. Die weitaus haeufigste Stufe.
    public const string Verwaltend = $"{nameof(Role.ADMINISTRATOR)},{nameof(Role.VERWALTUNG)}";

    /// Nur der Administrator: Benutzerkonten, Ereignisprotokoll, Vereinsdaten-Stammsatz.
    public const string NurAdministrator = nameof(Role.ADMINISTRATOR);
}
