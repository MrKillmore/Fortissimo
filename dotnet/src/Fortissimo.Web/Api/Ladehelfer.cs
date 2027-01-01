namespace Fortissimo.Web.Api;

/// Fehlerbehandlung fuer das `Laden()` einer Seite. Alle drei Helfer unterscheiden
/// `ApiFehler` (der Server hat etwas zu sagen) von allem anderen (Netzwerk, Timeout,
/// kaputte Antwort) - ein zu enger Fang liesse einen Netzwerkfehler durch und riesse die
/// Seite um.
public static class Ladehelfer
{
    /// Eine NEBENliste, deren Ausfall die Seite nicht umreissen darf: Bei einem Fehler kommt
    /// eine leere Liste zurueck, und die Aufloesung zeigt "#id" statt eines Namens.
    ///
    /// **Nur auf LISTEN anwenden, nie auf ein Formular** - eine Liste, die weniger zeigt,
    /// ist brauchbar; ein Formular, das weniger speichern kann, ist es nicht. Und nie auf
    /// die Hauptliste einer Seite: ohne sie gibt es nichts zu zeigen, ihr Ausfall gehoert
    /// gemeldet.
    public static async Task<List<T>> Notfalls<T>(Task<List<T>> aufgabe)
    {
        try { return await aufgabe; }
        catch (Exception) { return []; }
    }

    /// Dasselbe fuer eine EINZELauskunft: Faellt sie aus, kommt `null` zurueck und die Seite
    /// zeigt an dieser Stelle nichts. Es gelten dieselben zwei Regeln wie bei `Notfalls`.
    ///
    /// Eigener Name statt einer Ueberladung: Fuer ein `Task&lt;List&lt;T&gt;&gt;` waeren
    /// beide anwendbar (einmal mit T = Element, einmal mit T = List) und die Parametertypen
    /// danach gleich - der Aufruf waere mehrdeutig (CS0121).
    public static async Task<T?> NotfallsNichts<T>(Task<T> aufgabe) where T : class
    {
        try { return await aufgabe; }
        catch (Exception) { return null; }
    }

    /// Liefert die Fehlermeldung zum Anzeigen, `null` bei Erfolg. `allgemein` ist die
    /// Meldung fuer alles, was keine Servermeldung mitbringt; ueberschreibbar, weil eine
    /// Nebenabfrage etwas anderes zu sagen hat als die Hauptauskunft einer Seite.
    public static async Task<string?> Fehlermeldung(
        Func<Task> laden, string allgemein = "Die Daten konnten nicht geladen werden.")
    {
        try
        {
            await laden();
            return null;
        }
        catch (ApiFehler e)
        {
            return e.Message;
        }
        catch (Exception)
        {
            return allgemein;
        }
    }
}
