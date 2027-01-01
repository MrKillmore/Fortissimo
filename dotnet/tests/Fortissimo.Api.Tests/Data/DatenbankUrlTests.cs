using Fortissimo.Data;

namespace Fortissimo.Api.Tests.Data;

public class DatenbankUrlTests
{
    [Test]
    public void Uebersetzt_die_Prisma_URL_in_eine_Npgsql_Verbindung()
    {
        var v = DatenbankUrl.NachNpgsql("postgresql://fortissimo:ge%40heim@db:5432/fortissimo");
        Assert.That(v, Is.EqualTo("Host=db;Port=5432;Database=fortissimo;Username=fortissimo;Password=ge@heim"));
    }

    [Test]
    public void Nimmt_eine_fertige_Npgsql_Zeichenfolge_unveraendert()
    {
        Assert.That(DatenbankUrl.NachNpgsql("Host=x;Database=y"), Is.EqualTo("Host=x;Database=y"));
    }
}
