using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Shared.Protokoll;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Nachrichten;

/// `Zustellen`/`Wiederhole` laufen bewusst ohne await - ein haengendes SMTP-Relay darf die
/// Anfrage nicht blockieren - und dafuer in einem **eigenen** DI-Scope: im Scope der Anfrage
/// entsorgte ASP.NET Core den `FortissimoDbContext` von BenachrichtigungService beim Ende
/// der Anfrage, waehrend der Versand noch liefe (dasselbe Muster in
/// ProtokollService.Schreibe).
public sealed class NachrichtenService(
    NachrichtenRepository repository,
    IProtokoll protokoll,
    IServiceScopeFactory scopeFactory,
    ILogger<NachrichtenService> logger)
{
    /// Wie lange versendete Nachrichten samt Zustellprotokoll aufbewahrt werden. Drei Monate
    /// reichen, um einen Zustellfehler zu klaeren oder nachzusehen, was zu einem Termin
    /// verschickt wurde - aeltere Eintraege haben nur noch Datenschutz- und Speicherkosten
    /// (das Protokoll enthaelt E-Mail-Adressen).
    public const int AufbewahrungMonate = 3;

    /// Der Stichtag der Bereinigung: alles, was davor entstand, wird entfernt. Ausdruecklich
    /// in Europe/Berlin gerechnet (nicht ueber `jetzt.AddMonths` direkt auf dem UTC-Wert) -
    /// sonst verschoebe ein Sommer-/Winterzeit-Wechsel zwischen "jetzt" und dem Stichtag den
    /// Zeitpunkt um eine Stunde gegenueber dem, was ein Betrachter in Berlin als "vor drei
    /// Monaten" empfindet (siehe Common/Antwortfrist.cs fuer dasselbe Muster).
    public static DateTime BereinigungsStichtag(DateTime jetzt)
    {
        var lokal = Zeitzone.NachBerlin(jetzt);
        var stichtagLokal = DateTime.SpecifyKind(lokal.AddMonths(-AufbewahrungMonate), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(stichtagLokal, Zeitzone.Berlin);
    }

    public async Task<List<NachrichtDto>> FindAll() => (await repository.FindAll()).Select(Zu).ToList();

    public async Task<NachrichtDto> FindById(int id)
    {
        var nachricht = await repository.FindById(id);
        if (nachricht is null) throw HttpFehler.NichtGefunden($"Nachricht {id} existiert nicht");
        return Zu(nachricht);
    }

    public async Task<NachrichtDto> Create(CreateNachrichtDto dto, int erstelltVonUserId)
    {
        var nachricht = await repository.Create(new NachrichtSchreibDaten(
            dto.Betreff, dto.Text, dto.Kanaele.ToArray(), erstelltVonUserId, dto.EmpfaengerMitgliedIds));

        // Bewusst ohne await, siehe Klassenkommentar.
        _ = StarteZustellung(nachricht.Id);

        return Zu(nachricht);
    }

    public async Task ErneutSenden(int id)
    {
        var nachricht = await repository.FindById(id);
        if (nachricht is null) throw HttpFehler.NichtGefunden($"Nachricht {id} existiert nicht");
        if (BenachrichtigungService.VersandLaeuft(nachricht, DateTime.UtcNow))
            throw HttpFehler.Konflikt("Der Versand dieser Nachricht läuft bereits");

        // Bewusst ohne await, siehe Klassenkommentar.
        _ = StarteWiederholung(id);
    }

    /// Entfernt alle Nachrichten, die aelter als die Aufbewahrungsfrist sind - vom
    /// Hand-Endpunkt (`POST /nachrichten/bereinigen`) wie vom naechtlichen Zeitplan
    /// (NachrichtenBereinigung) gleichermassen aufgerufen.
    public async Task<BereinigungsErgebnis> Bereinige(DateTime jetzt)
    {
        var geloescht = await repository.LoescheAelterAls(BereinigungsStichtag(jetzt));
        return new BereinigungsErgebnis(geloescht);
    }

    private async Task StarteZustellung(int id)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<BenachrichtigungService>().Zustellen(id);
        }
        catch (Exception fehler)
        {
            logger.LogError(fehler, "Zustellung der Nachricht {Id} abgebrochen", id);
            await protokoll.Fehler(ProtokollBereich.NACHRICHTEN, $"Zustellung der Nachricht {id} abgebrochen", fehler.ToString());
        }
    }

    private async Task StarteWiederholung(int id)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<BenachrichtigungService>().Wiederhole(id);
        }
        catch (Exception fehler)
        {
            logger.LogError(fehler, "Wiederholung der Nachricht {Id} abgebrochen", id);
            await protokoll.Fehler(ProtokollBereich.NACHRICHTEN, $"Wiederholung der Nachricht {id} abgebrochen", fehler.ToString());
        }
    }

    private static NachrichtEmpfaengerDto ZuEmpfaenger(NachrichtEmpfaenger e) => new(e.Id, e.NachrichtId, e.MitgliedId);

    private static NachrichtZustellungDto ZuZustellung(NachrichtZustellung z) => new(
        z.Id, z.NachrichtId, z.MitgliedId, z.Kanal, z.Adresse, z.Status, z.Fehlertext, z.VersuchtAm, z.CreatedAt);

    private static NachrichtDto Zu(Nachricht n) => new(
        n.Id, n.Betreff, n.Text, n.Kanaele, n.ErstelltVonUserId, n.CreatedAt, n.ZustellungGestartetAm, n.ZustellungBeendetAm,
        n.AnhangDateiname, n.AnhangMimeType, n.AnhangInhalt,
        n.NachrichtEmpfaenger.Select(ZuEmpfaenger).ToList(),
        n.NachrichtZustellung.Select(ZuZustellung).ToList());
}
