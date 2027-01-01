using Fortissimo.Api.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fortissimo.Api.Tests.Common;

public class DatenbankFehlerTests
{
    private static DbUpdateException Pg(string sqlState, string constraint) =>
        new("db", new PostgresException("Fehler", "ERROR", "ERROR", sqlState, constraintName: constraint));

    [Test]
    public void Unique_Verletzung_wird_409_mit_Feldname()
    {
        var f = DatenbankFehler.Uebersetze(Pg("23505", "User_email_key"), "POST")!;
        Assert.That(f.StatusCode, Is.EqualTo(409));
        Assert.That(f.Message, Does.Contain("email"));
    }

    [Test]
    public void Fremdschluessel_bei_DELETE_wird_409()
    {
        var f = DatenbankFehler.Uebersetze(Pg("23503", "Mitglied_userId_fkey"), "DELETE")!;
        Assert.That(f.StatusCode, Is.EqualTo(409));
        Assert.That(f.Message, Does.Contain("verknüpft"));
    }

    [Test]
    public void Fremdschluessel_bei_POST_wird_400()
    {
        var f = DatenbankFehler.Uebersetze(Pg("23503", "Mitglied_userId_fkey"), "POST")!;
        Assert.That(f.StatusCode, Is.EqualTo(400));
        Assert.That(f.Message, Does.Contain("existiert nicht"));
    }

    [Test]
    public void Nicht_gefundene_Zeile_wird_404()
    {
        var f = DatenbankFehler.Uebersetze(new DbUpdateConcurrencyException("x"), "PATCH")!;
        Assert.That(f.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public void Unbekannter_DB_Fehler_wird_400_statt_500()
    {
        Assert.That(DatenbankFehler.Uebersetze(Pg("22001", ""), "POST")!.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public void Fremde_Ausnahmen_werden_nicht_uebersetzt()
    {
        Assert.That(DatenbankFehler.Uebersetze(new InvalidOperationException(), "GET"), Is.Null);
    }
}
