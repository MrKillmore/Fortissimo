using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Protokoll;

/// Das Ereignisprotokoll.
/// `Schreibe` wirft nie: ein Protokoll, das den Vorgang scheitern laesst, waere
/// schlimmer als ein fehlender Eintrag.
public sealed class ProtokollService(FortissimoDbContext db, IServiceScopeFactory scopeFactory, ILogger<ProtokollService> logger) : IProtokoll
{
    public static readonly IReadOnlyDictionary<ProtokollStufe, int> AufbewahrungTage = new Dictionary<ProtokollStufe, int>
        { [ProtokollStufe.INFO] = 90, [ProtokollStufe.WARNUNG] = 365, [ProtokollStufe.FEHLER] = 365 };
    public const int DetailsMax = 4000;
    public const int ListeMax = 500;

    public static Dictionary<ProtokollStufe, DateTime> Stichtage(DateTime jetzt) =>
        AufbewahrungTage.ToDictionary(kv => kv.Key, kv => jetzt.AddDays(-kv.Value));

    public Task Info(ProtokollBereich b, string text, string? details = null, string? benutzer = null) => Schreibe(ProtokollStufe.INFO, b, text, details, benutzer);
    public Task Warnung(ProtokollBereich b, string text, string? details = null, string? benutzer = null) => Schreibe(ProtokollStufe.WARNUNG, b, text, details, benutzer);
    public Task Fehler(ProtokollBereich b, string text, string? details = null, string? benutzer = null) => Schreibe(ProtokollStufe.FEHLER, b, text, details, benutzer);

    /// Schreibt ueber einen eigenen Scope (eigener DbContext) statt ueber den injizierten
    /// `db` des Aufrufers: kuenftige Fachdienste oeffnen eigene Transaktionen
    /// (`Database.BeginTransactionAsync`) und protokollieren darin - mit dem
    /// Aufrufer-DbContext wuerde der Eintrag mit einem Rollback verschwinden, das Gegenteil
    /// dessen, wofuer ein Protokoll da ist. Der eigene Scope macht den Schreibvorgang
    /// zudem unabhaengig von der Lebensdauer des Aufrufer-Scopes (siehe frueher
    /// AuthService.ProtokolliereResetAngefordert, das dasselbe Problem lokal umging).
    private async Task Schreibe(ProtokollStufe stufe, ProtokollBereich bereich, string text, string? details, string? benutzer)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var eigeneDb = scope.ServiceProvider.GetRequiredService<FortissimoDbContext>();
            eigeneDb.Protokolleintraege.Add(new Protokolleintrag
            {
                Stufe = stufe, Bereich = bereich, Text = text,
                Details = details is null ? null : details[..Math.Min(details.Length, DetailsMax)],
                Benutzer = benutzer, Zeitpunkt = DateTime.UtcNow,
            });
            await eigeneDb.SaveChangesAsync();
        }
        catch (Exception ex) { logger.LogError(ex, "Protokolleintrag konnte nicht geschrieben werden"); }
    }

    public async Task<List<ProtokollEintragDto>> Liste(ProtokollFilterDto filter)
    {
        var q = db.Protokolleintraege.AsNoTracking().AsQueryable();
        if (filter.Stufe is { } s) q = q.Where(e => e.Stufe == s);
        if (filter.Bereich is { } b) q = q.Where(e => e.Bereich == b);
        var suche = filter.Suche?.Trim();
        if (!string.IsNullOrEmpty(suche))
        {
            var muster = $"%{suche}%";
            q = q.Where(e => EF.Functions.ILike(e.Text, muster) || (e.Details != null && EF.Functions.ILike(e.Details, muster)) || (e.Benutzer != null && EF.Functions.ILike(e.Benutzer, muster)));
        }
        return await q.OrderByDescending(e => e.Zeitpunkt).Take(Math.Min(filter.Limit ?? ListeMax, ListeMax))
            .Select(e => new ProtokollEintragDto(e.Id, e.Zeitpunkt, e.Stufe, e.Bereich, e.Text, e.Details, e.Benutzer)).ToListAsync();
    }

    public async Task<BereinigungsErgebnis> Bereinige(DateTime jetzt, string? benutzer)
    {
        var geloescht = 0;
        foreach (var (stufe, stichtag) in Stichtage(jetzt))
            geloescht += await db.Protokolleintraege.Where(e => e.Stufe == stufe && e.Zeitpunkt < stichtag).ExecuteDeleteAsync();
        await Info(ProtokollBereich.SYSTEM, $"Protokoll bereinigt: {geloescht} Eintraege entfernt", benutzer: benutzer);
        return new BereinigungsErgebnis(geloescht);
    }
}
