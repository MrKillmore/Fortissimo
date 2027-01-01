using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.ZusageAntwort;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.ZusageAntwort;

/// Zu- und Absage ueber den Link aus der Erinnerungsmail - **ohne Anmeldung**
/// (siehe ZusageAntwortController).
///
/// Das ist kein Komfort, sondern fuer einen Teil der Empfaenger der einzige Weg:
/// Mitglieder ohne Benutzerkonto und Erziehungsberechtigte ohne Zugang bekommen die
/// Erinnerung zwar, koennten sonst aber nirgends antworten.
///
/// Das Geheimnis ist die Zufalls-UUID (v4, 122 Bit) des Zusagesatzes. Sie oeffnet
/// ausschliesslich diesen einen Termin: Wird die Mail weitergeleitet, ist nichts anderes
/// einsehbar - kein anderer Termin, keine Adresse, keine Mitgliederliste.
///
/// Kein eigenes Repository: ein einzelner Lesevorgang und ein einzelnes Update - eine
/// weitere Schicht waere hier nur Ballast.
public sealed class ZusageAntwortService(FortissimoDbContext db)
{
    private async Task<TerminZusage> Lade(string uuid)
    {
        // Bewusst nur der Name: mehr braucht die Seite nicht, und mehr soll ein
        // weitergeleiteter Link auch nicht preisgeben.
        var zusage = await db.TerminZusagen.AsNoTracking()
            .Include(z => z.Mitglied)
            .Include(z => z.Termin)
            .SingleOrDefaultAsync(z => z.Uuid == uuid);
        return zusage ?? throw HttpFehler.NichtGefunden("Dieser Link ist ungültig");
    }

    public async Task<ZusageAnsichtDto> Zeige(string uuid)
    {
        var zusage = await Lade(uuid);
        var jetzt = DateTime.UtcNow;
        var termin = zusage.Termin;

        return new ZusageAnsichtDto(
            $"{zusage.Mitglied.Vorname} {zusage.Mitglied.Nachname}",
            termin.Bezeichnung, termin.Datum, termin.Treffpunkt, termin.TreffpunktUhrzeit,
            termin.Auftrittsort, termin.AuftrittsortUhrzeit, zusage.Status,
            // Roher Stichtag fuer die Anzeige, Tagesende nur fuer den Vergleich.
            Antwortfrist.Stichtag(termin.Datum, termin.ZusageAblaufdatum),
            Antwortfrist.Ende(termin.Datum, termin.ZusageAblaufdatum) >= jetzt);
    }

    public async Task Antworte(string uuid, ZusageStatus status)
    {
        var zusage = await Lade(uuid);

        if (Antwortfrist.Ende(zusage.Termin.Datum, zusage.Termin.ZusageAblaufdatum) < DateTime.UtcNow)
            throw HttpFehler.Verboten("Die Frist für eine Rückmeldung ist abgelaufen");

        // Eine bereits gegebene Antwort darf geaendert werden, solange die Frist laeuft.
        await db.TerminZusagen.Where(z => z.Uuid == uuid).ExecuteUpdateAsync(s => s.SetProperty(z => z.Status, status));
    }
}
