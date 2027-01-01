using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Npgsql.NameTranslation;

namespace Fortissimo.Data;

public static class DbContextEinrichtung
{
    // Muss eine einzige, gemeinsam genutzte Instanz sein: AddDbContext registriert
    // DbContextOptions<T> standardmaessig scoped, das optionsAction-Delegat unten laeuft
    // also bei jeder echten HTTP-Anfrage erneut. Mit "new NpgsqlNullNameTranslator()" direkt
    // im Delegaten bekam jede Anfrage eine eigene Uebersetzer-Instanz und damit eine fuer EF
    // nicht wiedererkennbare Options-Konfiguration - Folge war ein frischer interner
    // ServiceProvider pro Anfrage und nach 20 Anfragen ManyServiceProvidersCreatedWarning als
    // Exception (im Pruefstand gegen den echten Container gefunden: GET /users und
    // POST /auth/login schlugen nach einigen Aufrufen mit 500 fehl). Eine gemeinsame Instanz
    // macht die Konfiguration bei jedem Aufruf referenzgleich, EF erkennt sie wieder und
    // baut den internen ServiceProvider nur einmal.
    private static readonly NpgsqlNullNameTranslator EnumUebersetzer = new();

    public static IServiceCollection AddFortissimoDbContext(this IServiceCollection services, string verbindung)
    {
        services.AddDbContext<FortissimoDbContext>(o => o.UseNpgsql(verbindung, npgsql =>
        {
            // Prisma-Enums heissen wie im Schema und tragen ihre Labels unveraendert.
            var t = EnumUebersetzer;
            npgsql.MapEnum<Role>("Role", nameTranslator: t);
            npgsql.MapEnum<EinzelprobeStatus>("EinzelprobeStatus", nameTranslator: t);
            npgsql.MapEnum<TerminStatus>("TerminStatus", nameTranslator: t);
            npgsql.MapEnum<ZusageStatus>("ZusageStatus", nameTranslator: t);
            npgsql.MapEnum<NachrichtKanal>("NachrichtKanal", nameTranslator: t);
            npgsql.MapEnum<Dokumentart>("Dokumentart", nameTranslator: t);
            npgsql.MapEnum<ZustellStatus>("ZustellStatus", nameTranslator: t);
            npgsql.MapEnum<KundeStatus>("KundeStatus", nameTranslator: t);
            npgsql.MapEnum<SpielauftragStatus>("SpielauftragStatus", nameTranslator: t);
            npgsql.MapEnum<Zahlungsart>("Zahlungsart", nameTranslator: t);
            npgsql.MapEnum<RechnungStatus>("RechnungStatus", nameTranslator: t);
            npgsql.MapEnum<ProtokollStufe>("ProtokollStufe", nameTranslator: t);
            npgsql.MapEnum<ProtokollBereich>("ProtokollBereich", nameTranslator: t);
        }));
        return services;
    }
}
