namespace Fortissimo.Web.Bausteine;

/// <summary>
/// Der Datensatz, an den ein soeben erzeugtes PDF aus der Vorschau heraus angehängt werden
/// kann (Wunsch des Nutzers vom 2026-09-16: „dass gerade erzeugte PDF an den aktuellen
/// datensatz anzuhängen").
///
/// Optional, weil es ihn nicht überall gibt: Beim Druck einer Mitgliederliste gibt es
/// keinen einen Datensatz, an den die Liste gehörte. Bei den Zusagen EINES Termins oder
/// der Anwesenheit EINER Probe dagegen schon - und genau dort ist das Anhängen nützlich.
/// </summary>
/// <param name="EntityType">
/// Muss einer der Werte aus `DateianhaengeService.ErlaubteEntityTypes` sein - gross
/// geschrieben („Termin", nicht „termin"), sonst weist der Server mit 400 ab.
/// </param>
/// <param name="Bezeichnung">Wofür der Datensatz steht, für die Rückmeldung an den Benutzer.</param>
///
/// **Keine Dateikategorie darin:** Die holt der Dialog selbst, und zwar erst beim Klick auf
/// „Anhängen". Sonst müsste jede aufrufende Seite die Kategorien laden, nur um einen Knopf
/// anzubieten, den vielleicht niemand drückt.
public sealed record Druckziel(string EntityType, int EntityId, string Bezeichnung);
