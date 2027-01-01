using Fortissimo.Data;
using Microsoft.Extensions.DependencyInjection;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Data;

/// Pruefstand-Fund (Task 11): `AddDbContext` registriert `DbContextOptions<T>` scoped -
/// das optionsAction-Delegat in `AddFortissimoDbContext` laeuft also bei jeder echten
/// HTTP-Anfrage (jede eigene Scope) erneut, nicht nur einmal beim Start. Mit einer bei
/// jedem Aufruf frisch erzeugten `NpgsqlNullNameTranslator`-Instanz erkannte EF die
/// Options-Konfiguration nie wieder und baute pro Anfrage einen neuen internen
/// ServiceProvider - nach 20 Anfragen wirft EF serienmaessig
/// ManyServiceProvidersCreatedWarning als Exception (im Container reproduziert: GET
/// /users und POST /auth/login schlugen nach wenigen Aufrufen mit 500 fehl). Dieser Test
/// nutzt bewusst NICHT `MitEntschaerfterEfWarnung()` (das ist ein reines
/// Testinfrastruktur-Anliegen fuer viele *verschiedene* Datenbanken, siehe
/// TestDbWarnungen.cs) - er soll die echte Produktionsregistrierung mit dertselben
/// Verbindung wiederholt durchlaufen, so wie es echte Anfragen tun.
public class DbContextEinrichtungTests
{
    [Test]
    public async Task Wiederholtes_Aufloesen_mit_derselben_Verbindung_baut_keine_neuen_internen_ServiceProvider()
    {
        var verbindung = await Datenbanken.NeuLeer("dbcontext_einrichtung");
        using var provider = new ServiceCollection().AddFortissimoDbContext(verbindung).BuildServiceProvider();

        // 25 > die von EF intern verwendete Schwelle von 20 - schlaegt ohne die
        // gemeinsam genutzte NpgsqlNullNameTranslator-Instanz zuverlaessig fehl.
        for (var i = 0; i < 25; i++)
        {
            using var scope = provider.CreateScope();
            Assert.That(() => scope.ServiceProvider.GetRequiredService<FortissimoDbContext>(), Throws.Nothing);
        }
    }
}
