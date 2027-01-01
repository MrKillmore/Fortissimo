namespace Fortissimo.Api.Benachrichtigungen;

/// Ein Empfaenger, so wie er aus den Stammdaten kommt - vor der Aufloesung in Adressen.
public sealed record AufzuloesenderEmpfaenger(
    int MitgliedId,
    string? Email,
    /// Adressen der hinterlegten Erziehungsberechtigten, in gepflegter Reihenfolge.
    IReadOnlyList<string?> ElternEmails,
    /// Wahr, wenn das Mitglied E-Mail abgewaehlt hat **und** ein Push-Abo besitzt.
    /// Betrifft ausschliesslich die eigene Adresse: Erziehungsberechtigte haben kein
    /// eigenes Push und wuerden sonst mit abgehaengt.
    bool EigeneAdresseUnterdruecken = false);

public sealed record ZustellZiel(
    int MitgliedId,
    /// null bedeutet: zu diesem Mitglied fuehrt kein Weg (KEINE_ADRESSE).
    string? Adresse);

/// Loest die Empfaenger einer Nachricht in konkrete E-Mail-Ziele auf. Reine Funktion,
/// keine Abhaengigkeiten - Ausloeser (Nachrichten, Erinnerungen; Kundenpost laeuft
/// separat) speisen hier ein.
public static class EmpfaengerAufloesung
{
    /// Zwei Durchgaenge, und das ist wesentlich: erst die eigenen Adressen aller
    /// Empfaenger, dann die Elternadressen. Sonst landete die Adresse eines Elternteils,
    /// das in der Liste hinter seinem Kind steht, beim Kind.
    ///
    /// Es wird bewusst nichts herausgefiltert: wer angekreuzt wurde, wird
    /// angeschrieben, auch ein ausgetretenes Mitglied.
    public static List<ZustellZiel> LoeseEmailZieleAuf(IReadOnlyList<AufzuloesenderEmpfaenger> empfaenger)
    {
        var ziele = new List<ZustellZiel>();
        var vergeben = new HashSet<string>();
        var erreicht = new HashSet<int>();

        void Ergaenze(int mitgliedId, string? adresse)
        {
            var schluessel = Normalisiere(adresse);
            if (schluessel is null) return;
            erreicht.Add(mitgliedId);
            if (!vergeben.Add(schluessel)) return;
            ziele.Add(new ZustellZiel(mitgliedId, adresse!.Trim()));
        }

        foreach (var e in empfaenger)
            if (!e.EigeneAdresseUnterdruecken) Ergaenze(e.MitgliedId, e.Email);

        foreach (var e in empfaenger)
            foreach (var eltern in e.ElternEmails)
                Ergaenze(e.MitgliedId, eltern);

        foreach (var e in empfaenger)
        {
            // Wer die eigene Adresse bewusst abgewaehlt hat, ist nicht "ohne Adresse" -
            // das ist kein Fehler, sondern seine Entscheidung, und im Postfach liegt die
            // Nachricht ohnehin.
            if (e.EigeneAdresseUnterdruecken) continue;
            if (!erreicht.Contains(e.MitgliedId)) ziele.Add(new ZustellZiel(e.MitgliedId, null));
        }

        return ziele;
    }

    private static string? Normalisiere(string? adresse)
    {
        var getrimmt = adresse?.Trim();
        return string.IsNullOrEmpty(getrimmt) ? null : getrimmt.ToLowerInvariant();
    }
}
