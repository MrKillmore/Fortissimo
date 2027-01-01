using System.Text.Json;

namespace Fortissimo.Web.Bausteine;

/// Welche Spalten sichtbar sind und wie breit sie stehen - je Tabelle, im Browser des
/// Benutzers. **Ausdruecklich nicht auf dem Server**: Das ist eine Ansichtssache dieses
/// Geraets, keine Stammdatenpflege.
///
/// `Angepasst` unterscheidet "noch nie gespeichert" von "gespeichert, aber zufaellig
/// leer" - ohne diese Unterscheidung sind ein frischer Stand und ein Stand, in dem der
/// Benutzer ausdruecklich alle Spalten wieder eingeblendet hat, nicht zu unterscheiden
/// (beide haben `Verborgen.Count == 0`). `Tabelle.razor.cs` setzt das Flag beim ersten
/// Anlegen einmal und persistiert dann sofort - siehe dort.
public sealed record SpaltenStand(HashSet<string> Verborgen, Dictionary<string, int> Breiten, bool Angepasst = false)
{
    public static SpaltenStand Leer() => new([], []);
}

public interface ISpaltenspeicher
{
    Task<SpaltenStand> Lade(string speicherId);
    Task Speichere(string speicherId, SpaltenStand stand);
}

public sealed class Spaltenspeicher(IBrowserSpeicher speicher) : ISpaltenspeicher
{
    private static string Schluessel(string speicherId) => $"fortissimo.spalten.{speicherId}";

    /// Umbenannte Spaltentitel, alt -> neu.
    ///
    /// **Warum das noetig ist**: Der Stand merkt sich verborgene Spalten unter ihrem TITEL
    /// (`stand.Verborgen.Contains(spalte.Titel)`). Wird eine Spalte umbenannt, steht der
    /// alte Titel im Speicher, der neue passt auf nichts - die Spalte gilt als sichtbar und
    /// taucht bei jedem wieder auf, der sie ausgeblendet hatte. Bei `StandardVerborgen`-
    /// Spalten ist das besonders aergerlich: Sie waren nie gewollt und stehen ploetzlich da.
    ///
    /// Angelegt mit B-17 (v3.1.10), als elf Spalten auf durchgaengige Benennung gebracht
    /// wurden. Wer kuenftig eine Spalte umbenennt, traegt sie hier ein - das ist billiger
    /// als die Frage, warum bei einem Benutzer wieder eine Spalte auftaucht.
    ///
    /// Der Titel ist je Tabelle eindeutig, tabellenuebergreifend aber nicht: "Angelegt am"
    /// gab es nur in den Einzelproben, "Preis" heisst anderswo weiterhin "Preis". Deshalb
    /// steht die `SpeicherId` dabei, und umgeschluesselt wird nur in ihrer eigenen Tabelle.
    private static readonly Dictionary<string, (string Alt, string Neu)[]> Umbenannt = new()
    {
        ["instrumententypen"] = [("Eignung", "Vortragsart")],
        ["nachricht-empfaenger"] = [("Postfach", "Konto")],
        ["termin-zusagen"] = [("Musiker", "Name")],
        ["probenreihe-termine"] = [("Angelegt am", "Angelegt")],
        ["ausruestung"] = [("Inv.-Nr.", "Inventarnummer"), ("Anschaffung", "Anschaffungsdatum"), ("Preis", "Anschaffungspreis")],
        ["musikstuecke"] = [("Dauer (min)", "Dauer")],
        // Nicht im urspruenglichen B-17-Befund, beim Nachmessen gefunden: In DERSELBEN
        // Liste stand "Geburtsdatum" neben "Eintritt" und "Austritt".
        ["mitglieder"] = [("Eintritt", "Eintrittsdatum"), ("Austritt", "Austrittsdatum")],
    };

    private static SpaltenStand Schluessleum(string speicherId, SpaltenStand stand)
    {
        if (!Umbenannt.TryGetValue(speicherId, out var paare)) return stand;

        foreach (var (alt, neu) in paare)
        {
            if (stand.Verborgen.Remove(alt)) stand.Verborgen.Add(neu);
            if (stand.Breiten.Remove(alt, out var breite)) stand.Breiten[neu] = breite;
        }
        return stand;
    }

    /// Ein unbekannter oder beschaedigter Eintrag darf die Seite nicht aufhalten - dann
    /// gilt eben der Standard.
    public async Task<SpaltenStand> Lade(string speicherId)
    {
        try
        {
            var roh = await speicher.Lese(Schluessel(speicherId));
            var stand = string.IsNullOrWhiteSpace(roh) ? null : JsonSerializer.Deserialize<SpaltenStand>(roh);
            return stand is null ? SpaltenStand.Leer() : Schluessleum(speicherId, stand);
        }
        catch (Exception)
        {
            return SpaltenStand.Leer();
        }
    }

    public Task Speichere(string speicherId, SpaltenStand stand) =>
        speicher.Schreibe(Schluessel(speicherId), JsonSerializer.Serialize(stand)).AsTask();
}
