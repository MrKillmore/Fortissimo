using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Erinnerungen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Erinnerungen;

/// Die automatischen Erinnerungen des Vereins.
///
/// Erinnerungen werden als **normale Nachrichten** angelegt und ueber die Zustellschicht
/// verschickt. Damit haben sie dasselbe Zustellprotokoll wie von Hand geschriebene Post,
/// die Verwaltung sieht sie in ihrer Uebersicht, und Fehlgeschlagenes laesst sich dort
/// erneut senden. Der taegliche Anstoss (0 7 * * * Europe/Berlin) steht in
/// <see cref="ErinnerungenLauf"/> - hier nur die Fachlogik, damit sie ohne Zeitplan
/// testbar bleibt.
public sealed class ErinnerungenService(
    FortissimoDbContext db, BenachrichtigungService benachrichtigung, Konfiguration konfig, LaufOptionen optionen)
{
    /// Tage vor dem Termin, an denen die Erinnerung an die Zusager rausgeht.
    private const int VorlaufTage = 3;

    /// Mahnt offene Zusagen, gestaffelt nach der verbleibenden Zeit bis zur Frist, und
    /// buendelt je Mitglied zu **einer** Nachricht: Wer fuenf offene Termine hat, bekommt
    /// eine Mail mit fuenf Zeilen und nicht fuenf Mails.
    public async Task<ZusageErinnerungErgebnisDto> ZusageErinnerungen(DateTime jetzt, int? terminId = null)
    {
        // Stornierte Termine mahnen niemanden mehr: Wer einen abgesagten Auftritt noch
        // zusagen soll, wird nach etwas gefragt, das nicht stattfindet. Gilt auch fuer den
        // Anstoss aus einem einzelnen Termin heraus - dort waere es sonst der Verwaltung
        // ueberlassen, daran zu denken.
        var query = db.TerminZusagen.Where(z =>
            z.Status == ZusageStatus.OFFEN && z.Termin.Status != TerminStatus.STORNIERT);
        if (terminId is { } id) query = query.Where(z => z.TerminId == id);

        var offene = await query
            .Include(z => z.Mitglied)
            .Include(z => z.Termin)
            // Nur die juengste zaehlt - sie bestimmt, ob der Abstand erreicht ist.
            .Include(z => z.ZusageErinnerung.OrderByDescending(e => e.GesendetAm).Take(1))
            .OrderBy(z => z.Id)
            .AsSplitQuery()
            .ToListAsync();

        // Der taegliche Lauf staffelt, um nicht jeden Morgen zu mahnen. Ein Anstoss aus
        // einem einzelnen Termin heraus ist dagegen eine bewusste Einzelaktion der
        // Verwaltung - dort werden alle offenen Zusager erinnert, ohne auf den naechsten
        // Staffelungsschritt zu warten.
        var werte = Staffelungswerte.Aus(await optionen.Werte<ErinnerungenLauf>());
        var faellige = terminId is not null
            ? offene
            : offene.Where(z => Staffelung.ErinnerungFaellig(
                Antwortfrist.Ende(z.Termin.Datum, z.Termin.ZusageAblaufdatum),
                z.ZusageErinnerung.FirstOrDefault()?.GesendetAm,
                jetzt,
                werte)).ToList();

        var jeMitglied = faellige.GroupBy(z => z.MitgliedId).ToList();

        foreach (var gruppe in jeMitglied)
        {
            var zusagen = gruppe.ToList();
            var mitglied = zusagen[0].Mitglied;
            var termine = zusagen.Select(z => new OffenerTermin(
                z.Uuid, z.Termin.Bezeichnung, z.Termin.Datum, Antwortfrist.Stichtag(z.Termin.Datum, z.Termin.ZusageAblaufdatum))).ToList();

            var (betreff, text) = Texte.ZusageErinnerungText($"{mitglied.Vorname} {mitglied.Nachname}", termine, konfig.AppBasisUrl);

            var nachricht = new Nachricht { Betreff = betreff, Text = text, Kanaele = [NachrichtKanal.PUSH, NachrichtKanal.EMAIL], ErstelltVonUserId = null };
            db.Nachrichten.Add(nachricht);
            await db.SaveChangesAsync();
            db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = nachricht.Id, MitgliedId = gruppe.Key });

            // Erst vermerken, dann zustellen: Bricht die Zustellung ab, wird morgen nicht
            // erneut gemahnt - die Nachricht liegt vollstaendig vor und laesst sich in der
            // Uebersicht erneut senden. Andersherum drohte taeglich neue Post.
            db.ZusageErinnerungen.AddRange(zusagen.Select(z => new ZusageErinnerung { TerminZusageId = z.Id }));
            await db.SaveChangesAsync();

            await benachrichtigung.Zustellen(nachricht.Id);
        }

        return new ZusageErinnerungErgebnisDto(jeMitglied.Count, faellige.Count);
    }

    /// Erinnert wenige Tage vorher an bereits zugesagte Termine - **eine** Nachricht je
    /// Termin an alle Zusager, mit dem Kalendereintrag im Anhang.
    public async Task<TerminErinnerungErgebnisDto> TerminErinnerungen(DateTime jetzt)
    {
        // Ausgeschaltet heisst: gar nichts tun, auch keinen Versandvermerk setzen. Wird der Schalter wieder
        // eingeschaltet, erinnert der naechste Lauf alle Termine, die dann noch im Vorlauf-Fenster liegen.
        var schalter = await optionen.Werte<ErinnerungenLauf>();
        if (schalter[ErinnerungenLauf.OptionErinnerungVorTermin] == 0) return new TerminErinnerungErgebnisDto(0, 0);

        // "heute" ausdruecklich in Europe/Berlin bestimmt, NICHT ueber jetzt.Date (UTC).
        // Termin.Datum steht als UTC-Mitternacht des Kalendertags in der DB (siehe
        // ZeitstempelKonvention); das Vorlauf-Fenster muss in derselben Darstellung
        // verglichen werden. Zwischen Berlin 00:00 und 01:00 (Winter) bzw. 02:00 (Sommer)
        // zeigt jetzt.Date noch auf den vorigen UTC-Kalendertag - ein Termin von "gestern"
        // (Berlin, also bereits vorbei) waere in diesem Fenster faelschlich noch im
        // Vorlauf-Fenster, ein Termin von "heute" faelschlich noch ausserhalb. Dasselbe
        // Muster wie ZusagenRepository.FindKandidatenIds (siehe dort fuer den Bug, den das
        // vermeidet) und Antwortfrist.Ende.
        var ab = Zeitzone.HeuteAlsUtcMitternacht(jetzt);
        var bis = ab.AddDays(VorlaufTage);

        var termine = await db.Termine
            // Stornierte Termine erinnern nicht: Die Zusager haben zwar zugesagt, aber der
            // Termin faellt aus - eine Erinnerung samt Kalendereintrag waere schlicht falsch.
            .Where(t => t.Datum >= ab && t.Datum <= bis && t.ErinnerungVorTerminGesendetAm == null
                        && t.Status != TerminStatus.STORNIERT)
            .Include(t => t.TerminZusage.Where(z => z.Status == ZusageStatus.ZUGESAGT))
            .OrderBy(t => t.Id)
            .ToListAsync();

        var verschickt = 0;
        var empfaenger = 0;

        foreach (var termin in termine)
        {
            if (termin.TerminZusage.Count > 0)
            {
                var (betreff, text) = Texte.TerminErinnerungText(new BevorstehenderTermin(
                    termin.Bezeichnung, termin.Datum, termin.Treffpunkt, termin.TreffpunktUhrzeit, termin.Auftrittsort, termin.AuftrittsortUhrzeit));

                var nachricht = new Nachricht
                {
                    Betreff = betreff,
                    Text = text,
                    Kanaele = [NachrichtKanal.PUSH, NachrichtKanal.EMAIL],
                    ErstelltVonUserId = null,
                    AnhangDateiname = "termin.ics",
                    AnhangInhalt = Kalender.ErzeugeIcs(termin, konfig.Vereinsname),
                    AnhangMimeType = "text/calendar; charset=utf-8",
                };
                db.Nachrichten.Add(nachricht);
                await db.SaveChangesAsync();
                db.NachrichtEmpfaenger.AddRange(termin.TerminZusage.Select(z => new NachrichtEmpfaenger { NachrichtId = nachricht.Id, MitgliedId = z.MitgliedId }));
                await db.SaveChangesAsync();

                await benachrichtigung.Zustellen(nachricht.Id);
                verschickt += 1;
                empfaenger += termin.TerminZusage.Count;
            }

            // Auch ohne Zusager vermerken, sonst prueft der Lauf diesen Termin jeden Tag
            // aufs Neue, ohne dass sich etwas aendert. Wird sofort gespeichert (nicht erst
            // am Ende der Schleife gesammelt): schlaegt ein spaeterer Termin fehl, darf das
            // nicht dazu fuehren, dass dieser hier beim naechsten Lauf ein zweites Mal
            // verschickt wird.
            termin.ErinnerungVorTerminGesendetAm = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        return new TerminErinnerungErgebnisDto(verschickt, empfaenger);
    }
}
