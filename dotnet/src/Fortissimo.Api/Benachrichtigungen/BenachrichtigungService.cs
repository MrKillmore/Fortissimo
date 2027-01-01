using Fortissimo.Api.Common;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Push;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using System.Text;
// Namensalias noetig: "Mail" ist hier sowohl der Namensraum (Fortissimo.Api.Mail) als
// auch der darin liegende Typ - unqualifiziert waere das mehrdeutig (CS0118).
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Benachrichtigungen;

/// Die eine Stelle, die beantwortet, wer etwas auf welchem Weg unter welcher Adresse
/// bekommt. Alle Ausloeser speisen hier ein, statt die Aufloesung zu wiederholen.
///
/// Die Abhaengigkeit zeigt nur in eine Richtung: Nachrichten/Erinnerungen/Mein rufen
/// diesen Dienst auf, nie umgekehrt.
public sealed class BenachrichtigungService(FortissimoDbContext db, IMailVersand mail, IPush push, Konfiguration konfig, ILogger<BenachrichtigungService> logger)
{
    /// Nach dieser Zeit gilt ein Versand als abgestuerzt und darf neu gestartet werden.
    /// Ohne diese Grenze bliebe eine Nachricht fuer immer gesperrt, wenn der Container
    /// mitten im Versand endet und das Ende nie geschrieben wird.
    public const int VersandZeitgrenzeMs = 10 * 60 * 1000;

    private const int FehlertextMaxlaenge = 500;

    public static bool VersandLaeuft(Nachricht nachricht, DateTime jetzt)
    {
        if (nachricht.ZustellungGestartetAm is not { } gestartet) return false;
        if (nachricht.ZustellungBeendetAm is not null) return false;
        return (jetzt - gestartet).TotalMilliseconds < VersandZeitgrenzeMs;
    }

    public async Task Zustellen(int nachrichtId)
    {
        var nachricht = await db.Nachrichten
            .Include(n => n.ErstelltVonUser)
            .Include(n => n.NachrichtEmpfaenger).ThenInclude(e => e.Mitglied).ThenInclude(m => m.User).ThenInclude(u => u!.PushAbo)
            .Include(n => n.NachrichtEmpfaenger).ThenInclude(e => e.Mitglied).ThenInclude(m => m.ErziehungsberechtigungKind).ThenInclude(b => b.Erziehungsberechtigter)
            .Include(n => n.NachrichtZustellung)
            .AsSplitQuery()
            .SingleOrDefaultAsync(n => n.Id == nachrichtId);

        if (nachricht is null)
        {
            logger.LogWarning("Zustellung fuer unbekannte Nachricht {Id} angefordert", nachrichtId);
            return;
        }

        // Push zuerst, denn er ist unabhaengig vom E-Mail-Versand: Eine Nachricht ohne
        // E-Mail-Kanal soll trotzdem auf dem Handy anklopfen.
        if (nachricht.Kanaele.Contains(NachrichtKanal.PUSH))
            await StupseAn(nachricht);

        // Das Postfach ist keine Zustellung, die scheitern kann - es entsteht bereits
        // ueber NachrichtEmpfaenger. Protokolliert wird nur E-Mail.
        if (!nachricht.Kanaele.Contains(NachrichtKanal.EMAIL)) return;

        // Zuerst als laufend markieren, dann erst Zeilen anlegen. Andersherum gaebe es
        // ein Fenster, in dem VersandLaeuft() noch false meldet, obwohl der Versand
        // schon begonnen hat - ein zweiter Aufruf kaeme am 409-Schutz vorbei und
        // schickte dieselbe Mail ein zweites Mal.
        nachricht.ZustellungGestartetAm = DateTime.UtcNow;
        nachricht.ZustellungBeendetAm = null;
        await db.SaveChangesAsync();

        if (nachricht.NachrichtZustellung.Count == 0)
        {
            var empfaenger = nachricht.NachrichtEmpfaenger.Select(e => new AufzuloesenderEmpfaenger(
                e.Mitglied.Id,
                e.Mitglied.Email,
                e.Mitglied.ErziehungsberechtigungKind.Select(b => (string?)b.Erziehungsberechtigter.Email).ToList(),
                // Die Bedingung wird bei JEDER Zustellung neu geprueft, nicht beim Setzen der
                // Einstellung: Wer sein letztes Geraet abmeldet, bekommt dadurch von selbst
                // wieder E-Mail. So faellt niemand hinten runter.
                !e.Mitglied.BenachrichtigungPerEmail && (e.Mitglied.User?.PushAbo.Count ?? 0) > 0
            )).ToList();

            var ziele = EmpfaengerAufloesung.LoeseEmailZieleAuf(empfaenger);
            db.NachrichtZustellungen.AddRange(ziele.Select(z => new NachrichtZustellung
            {
                NachrichtId = nachrichtId,
                MitgliedId = z.MitgliedId,
                Kanal = NachrichtKanal.EMAIL,
                Adresse = z.Adresse,
                Status = z.Adresse is not null ? ZustellStatus.OFFEN : ZustellStatus.KEINE_ADRESSE,
            }));
            await db.SaveChangesAsync();
        }

        try
        {
            var offene = await db.NachrichtZustellungen
                .Where(z => z.NachrichtId == nachrichtId && z.Status == ZustellStatus.OFFEN)
                .ToListAsync();

            foreach (var zeile in offene)
            {
                // Fehler werden je Adresse aufgefangen: eine falsch geschriebene Adresse
                // darf die uebrigen Empfaenger nicht um ihre Post bringen.
                try
                {
                    await mail.Sende(new MailNachricht(
                        zeile.Adresse!,
                        nachricht.Betreff,
                        nachricht.Text,
                        // Automatisch erzeugte Nachrichten haben keinen Absender; ohne
                        // Reply-To laufen Antworten ueber die Vereinsadresse ins
                        // Vereinspostfach.
                        nachricht.ErstelltVonUser?.Email,
                        nachricht.AnhangDateiname is not null && nachricht.AnhangInhalt is not null
                            ? new MailAnhang(nachricht.AnhangDateiname, Encoding.UTF8.GetBytes(nachricht.AnhangInhalt), nachricht.AnhangMimeType ?? "application/octet-stream")
                            : null));
                    zeile.Status = ZustellStatus.GESENDET;
                    zeile.Fehlertext = null;
                    zeile.VersuchtAm = DateTime.UtcNow;
                }
                catch (Exception fehler)
                {
                    var text = fehler.Message;
                    zeile.Status = ZustellStatus.FEHLGESCHLAGEN;
                    zeile.Fehlertext = text.Length > FehlertextMaxlaenge ? text[..FehlertextMaxlaenge] : text;
                    zeile.VersuchtAm = DateTime.UtcNow;
                    logger.LogWarning("Zustellung {Id} fehlgeschlagen: {Fehler}", zeile.Id, text);
                }
            }
            await db.SaveChangesAsync();
        }
        finally
        {
            nachricht.ZustellungBeendetAm = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
    }

    /// Schickt den Anstupser an alle Geraete der Empfaenger mit Benutzerkonto.
    ///
    /// Nur der **Betreff** geht mit, nie der Text: Push-Meldungen erscheinen auf dem
    /// Sperrbildschirm, wo auch Unbeteiligte mitlesen. Der Betreff ist ohnehin die
    /// Kurzfassung, der Rest wartet im Postfach.
    ///
    /// Fehler bleiben hier: Push ist ein Zusatz - dass er scheitert, darf den
    /// E-Mail-Versand nicht aufhalten.
    private async Task StupseAn(Nachricht nachricht)
    {
        foreach (var empfaenger in nachricht.NachrichtEmpfaenger)
        {
            var userId = empfaenger.Mitglied.UserId;
            if (userId is null) continue;

            try
            {
                await push.SendeAn(userId.Value, new PushMeldung(konfig.Vereinsname, nachricht.Betreff, "/mein/nachrichten"));
            }
            catch (Exception fehler)
            {
                logger.LogWarning("Push an Benutzer {UserId} fehlgeschlagen: {Fehler}", userId, fehler.Message);
            }
        }
    }

    /// Wiederholt den Versand. Fehlgeschlagene Zeilen werden zurueckgesetzt; Zeilen,
    /// die auf OFFEN stehen geblieben sind (Container-Neustart mitten im Versand),
    /// arbeitet Zustellen() ohnehin ab. KEINE_ADRESSE bleibt unberuehrt - dort aendert
    /// eine Wiederholung nichts.
    public async Task Wiederhole(int nachrichtId)
    {
        await db.NachrichtZustellungen
            .Where(z => z.NachrichtId == nachrichtId && z.Status == ZustellStatus.FEHLGESCHLAGEN)
            .ExecuteUpdateAsync(s => s.SetProperty(z => z.Status, ZustellStatus.OFFEN).SetProperty(z => z.Fehlertext, (string?)null));
        await Zustellen(nachrichtId);
    }
}
