using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Erinnerungen;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Termine;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Termine;

/// <summary>
/// Benachrichtigt alle Mitglieder mit einer Zusage an einem Termin vorab, auf Knopfdruck.
/// </summary>
/// <remarks>
/// <para>
/// Eine reine Information ohne Antwortlink und ohne Folgeaktion. Sie berührt die Erinnerungsautomatik nicht:
/// <see cref="Termin.ErinnerungVorTerminGesendetAm"/> bleibt unverändert, und die Erinnerungsläufe laufen wie zuvor.
/// </para>
/// <para>
/// Empfänger sind alle Mitglieder, für die eine Zusage erzeugt wurde, unabhängig vom Antwortstand. Die Auflösung
/// zu Adressen (Erziehungsberechtigte, Push) übernimmt <see cref="BenachrichtigungService"/>. Der Versand ist
/// beliebig oft wiederholbar; es gibt weder Sperre noch Warnung.
/// </para>
/// </remarks>
/// <param name="db">Der Datenbankkontext.</param>
/// <param name="benachrichtigung">Der Dienst, der Nachrichten über Push und E-Mail zustellt.</param>
public sealed class VorabbenachrichtigungService(FortissimoDbContext db, BenachrichtigungService benachrichtigung)
{
    /// <summary>
    /// Stellt die Nachricht zusammen, ohne etwas zu versenden.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <param name="vortext">Ein freier Text vor den Termindetails, oder <see langword="null"/>.</param>
    /// <returns>Eine Task, deren Ergebnis Empfängerzahl, Betreff und Text enthält.</returns>
    /// <exception cref="HttpFehler">Der Termin existiert nicht (404), ist storniert oder hat keine Zusagen (409).</exception>
    public async Task<VorabbenachrichtigungVorschauDto> Vorschau(int terminId, string? vortext)
    {
        var (termin, mitgliedIds) = await LadeVoraussetzungen(terminId);
        var text = Texte.VorabbenachrichtigungText(ZuBevorstehendem(termin), vortext);
        return new VorabbenachrichtigungVorschauDto(mitgliedIds.Count, text.Betreff, text.Text);
    }

    /// <summary>
    /// Legt die Nachricht an und stellt sie über Push und E-Mail zu.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <param name="vortext">Ein freier Text vor den Termindetails, oder <see langword="null"/>.</param>
    /// <param name="erstelltVonUserId">Die Id des Benutzers, der den Versand auslöst.</param>
    /// <returns>Eine Task, deren Ergebnis die Zahl der Empfänger enthält.</returns>
    /// <exception cref="HttpFehler">Der Termin existiert nicht (404), ist storniert oder hat keine Zusagen (409).</exception>
    public async Task<VorabbenachrichtigungErgebnisDto> Sende(int terminId, string? vortext, int erstelltVonUserId)
    {
        var (termin, mitgliedIds) = await LadeVoraussetzungen(terminId);
        var text = Texte.VorabbenachrichtigungText(ZuBevorstehendem(termin), vortext);

        var nachricht = new Nachricht
        {
            Betreff = text.Betreff,
            Text = text.Text,
            Kanaele = [NachrichtKanal.PUSH, NachrichtKanal.EMAIL],
            ErstelltVonUserId = erstelltVonUserId,
        };
        db.Nachrichten.Add(nachricht);
        await db.SaveChangesAsync();

        db.NachrichtEmpfaenger.AddRange(mitgliedIds.Select(m => new NachrichtEmpfaenger { NachrichtId = nachricht.Id, MitgliedId = m }));
        await db.SaveChangesAsync();

        await benachrichtigung.Zustellen(nachricht.Id);
        return new VorabbenachrichtigungErgebnisDto(mitgliedIds.Count);
    }

    /// <summary>
    /// Lädt den Termin und die Empfänger und prüft, ob ein Versand sinnvoll ist.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <returns>Eine Task, deren Ergebnis den Termin und die Ids der Empfänger enthält.</returns>
    /// <exception cref="HttpFehler">Der Termin existiert nicht (404), ist storniert oder hat keine Zusagen (409).</exception>
    private async Task<(Termin Termin, List<int> MitgliedIds)> LadeVoraussetzungen(int terminId)
    {
        var termin = await db.Termine.AsNoTracking().SingleOrDefaultAsync(t => t.Id == terminId)
            ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");

        if (termin.Status == TerminStatus.STORNIERT)
            throw HttpFehler.Konflikt("Der Termin ist storniert — eine Vorabbenachrichtigung ist nicht möglich.");

        var mitgliedIds = await db.TerminZusagen.AsNoTracking()
            .Where(z => z.TerminId == terminId)
            .Select(z => z.MitgliedId)
            .Distinct()
            .ToListAsync();
        if (mitgliedIds.Count == 0)
            throw HttpFehler.Konflikt("Für diesen Termin wurden noch keine Zusagen erzeugt — es gibt niemanden zu benachrichtigen.");

        return (termin, mitgliedIds);
    }

    /// <summary>
    /// Reduziert den Termin auf die Angaben, die in der Nachricht stehen.
    /// </summary>
    /// <param name="termin">Der Termin.</param>
    /// <returns>Die Termindetails für den Nachrichtentext.</returns>
    private static BevorstehenderTermin ZuBevorstehendem(Termin termin) => new(
        termin.Bezeichnung, termin.Datum, termin.Treffpunkt, termin.TreffpunktUhrzeit, termin.Auftrittsort, termin.AuftrittsortUhrzeit);
}
