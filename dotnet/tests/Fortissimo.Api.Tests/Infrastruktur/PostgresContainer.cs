using Testcontainers.PostgreSql;

// Bewusst im Wurzel-Namespace: ein [SetUpFixture] gilt fuer alle Tests im
// eigenen Namespace und dessen Unter-Namespaces. In Fortissimo.Api.Tests.Infrastruktur
// erreichte es die Lesetests in Fortissimo.Api.Tests.Data nicht (Geschwister-Namespace) -
// der Container blieb ungestartet ("Container läuft nicht").
namespace Fortissimo.Api.Tests;

[SetUpFixture]
public class PostgresContainer
{
    private static PostgreSqlContainer? container;
    public static string Verbindung => container?.GetConnectionString() ?? throw new InvalidOperationException("Container läuft nicht");

    [OneTimeSetUp]
    public async Task Start()
    {
        // Default max_connections (100) reicht nicht: Jede Testklasse mit eigener ApiFabrik
        // oder eigener Testdatenbank oeffnet ihren eigenen Npgsql-Pool auf einer eigenen
        // Datenbank. Es sind inzwischen rund fuenfzig solcher Fixtures, jede mit
        // MaxPoolSize=5 (siehe Datenbanken.NeuLeer) - rechnerisch also bis zu etwa 250
        // gleichzeitig gehaltene Verbindungen gegen ein Limit von 300. Das reicht, solange
        // sequenziell gelaufen wird; wer parallelisiert, muss diese Rechnung neu aufmachen.
        container = new PostgreSqlBuilder("postgres:16.4-alpine").WithCommand("-c", "max_connections=300").Build();
        await container.StartAsync();
    }

    [OneTimeTearDown]
    public async Task Stop() { if (container is not null) await container.DisposeAsync(); }
}
