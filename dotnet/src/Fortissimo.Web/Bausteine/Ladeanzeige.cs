namespace Fortissimo.Web.Bausteine;

/// Der gemeinsame Ladezustand der ganzen Anwendung - damit das Abzeichen in der Kopfleiste
/// sich dreht, solange irgendwo Daten unterwegs sind (Wunsch des Nutzers vom 2026-09-15:
/// "der Ladefortschritt in der Top-Bar mit dem Logo, das sich dreht").
///
/// **Ein Zaehler, kein bool.** Die Statistik-Uebersicht laedt fuenf Auswertungen
/// gleichzeitig, jede mit eigenem `Ladezustand`; waere das hier ein Schalter, loeschte die
/// erste fertige Auswertung die Anzeige fuer die vier noch laufenden.
public sealed class Ladeanzeige
{
    private int laufende;

    public bool Laeuft => laufende > 0;

    /// Meldet sich, wenn sich die Anzahl der laufenden Ladevorgaenge geaendert hat - aber
    /// NICHT bei jedem An- und Abmelden, sondern nur beim Wechsel zwischen "nichts laeuft"
    /// und "etwas laeuft". Alles andere waere ein Rendern des Layouts ohne sichtbaren
    /// Unterschied.
    public event Action? Geaendert;

    public void Anmelden()
    {
        laufende++;
        if (laufende == 1) Geaendert?.Invoke();
    }

    /// Nie unter null: Ein `Ladezustand`, der beim Entsorgen abmeldet, obwohl er schon beim
    /// Wechsel auf `Laeuft=false` abgemeldet hat, wuerde den Zaehler sonst ins Minus
    /// druecken - und die Anzeige bliebe beim naechsten Ladevorgang aus.
    public void Abmelden()
    {
        if (laufende == 0) return;
        laufende--;
        if (laufende == 0) Geaendert?.Invoke();
    }
}
