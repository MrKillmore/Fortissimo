namespace Fortissimo.Web.Bausteine;

/// Was "Pflichtfeld leer" heisst - an genau einer Stelle, fuer `FormularDialog` und
/// `FormularSeite` gleichermassen.
///
/// **Warum es das ueberhaupt gibt**: `Required="true"` an einem `MudTextField` wirkt nur
/// innerhalb einer `MudForm` oder ueber `For` plus `DataAnnotationsValidator`. Beide
/// Formularrahmen tragen ein blankes `&lt;EditForm&gt;` ohne Validator - dort liefert
/// `EditContext.Validate()` immer `true` und `OnValidSubmit` feuert immer, ein geleertes
/// Pflichtfeld ginge also ungeprueft als `PATCH` hinaus.
///
/// `Required="true"` bleibt trotzdem an den Feldern stehen: MudBlazor zeichnet damit den
/// Stern, und **der** sagt dem Benutzer, welches Feld fehlt.
public static class Pflichtfeld
{
    /// `true`, sobald eines der genannten Felder fehlt. Leerraum zaehlt als leer - der
    /// Server trimmt ihn ohnehin weg. Ohne Liste fehlt nichts.
    public static bool Fehlt(IReadOnlyList<string?>? felder) =>
        felder is not null && felder.Any(string.IsNullOrWhiteSpace);
}
