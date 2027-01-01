using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Termine;

/// `GET /termine/{id}/besetzung` - Soll und Ist der Besetzung eines Termins.
///
/// Der Aufbau spannt bewusst ZWEI Vortragsarten und ZWEI Instrumententypen auf: Nur so
/// laesst sich zeigen, dass die Uebersicht die Zuordnung der falschen Vortragsart nicht
/// mitzaehlt - mit einer einzigen Vortragsart waere jede Zusicherung darueber wertlos.
public class TerminBesetzungTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int marschId;
    private int konzertId;
    private int floeteId;
    private int trommelId;
    private int mitgliedsstatusId;

    /// Terminart MIT Vortragsart (Marsch), Mindestbesetzung Floete 1. Stimme: 3.
    private int terminartMitId;

    /// Terminart OHNE Vortragsart - derselbe Aufbau, nur das eine Feld fehlt.
    private int terminartOhneId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("termin-besetzung");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        var vortragsarten = (await Hole("/stammdaten/vortragsarten")).EnumerateArray().ToArray();
        marschId = vortragsarten[0].GetProperty("id").GetInt32();
        konzertId = vortragsarten[1].GetProperty("id").GetInt32();

        mitgliedsstatusId = (await Hole("/stammdaten/mitgliedsstatus")).EnumerateArray().First().GetProperty("id").GetInt32();

        floeteId = await NeuerInstrumententyp("Floete-Be");
        trommelId = await NeuerInstrumententyp("Trommel-Be");

        terminartMitId = await NeueTerminart("Umzug-Be", marschId,
            [new { instrumententypId = floeteId, stimme = 1, anzahl = 3 }]);
        terminartOhneId = await NeueTerminart("Feier-Be", null,
            [new { instrumententypId = floeteId, stimme = 1, anzahl = 3 }]);
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private async Task<JsonElement> Hole(string pfad)
    {
        using var req = Anfrage(HttpMethod.Get, pfad, adminToken);
        var antwort = await client.SendAsync(req);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.OK), pfad);
        return await antwort.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<JsonElement> Sende(HttpMethod methode, string pfad, object rumpf, HttpStatusCode erwartet)
    {
        using var req = Anfrage(methode, pfad, adminToken, rumpf);
        var antwort = await client.SendAsync(req);
        Assert.That(antwort.StatusCode, Is.EqualTo(erwartet), $"{methode} {pfad}");
        return await antwort.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<int> NeuerInstrumententyp(string wert) =>
        (await Sende(HttpMethod.Post, "/instrumententypen",
            new { wert, vortragsartIds = new[] { marschId, konzertId } }, HttpStatusCode.Created))
        .GetProperty("id").GetInt32();

    private async Task<int> NeueTerminart(string wert, int? vortragsartId, object[] mindestbesetzung) =>
        (await Sende(HttpMethod.Post, "/terminarten",
            new { wert, vortragsartId, mindestbesetzung }, HttpStatusCode.Created))
        .GetProperty("id").GetInt32();

    private async Task<int> NeuerTermin(string bezeichnung, int terminartId) =>
        (await Sende(HttpMethod.Post, "/termine",
            new { bezeichnung, datum = "2026-06-01", terminartId }, HttpStatusCode.Created))
        .GetProperty("id").GetInt32();

    /// Legt ein Mitglied an, ordnet ihm fuer `vortragsartId` ein Instrument zu und gibt ihm
    /// zu `terminId` eine Zusage im gewuenschten Stand.
    private async Task<int> Spieler(string nachname, int vortragsartId, int instrumententypId, int stimme,
        int terminId, ZusageStatus status)
    {
        var mitgliedId = (await Sende(HttpMethod.Post, "/mitglieder",
            new { vorname = "Be", nachname, mitgliedsstatusId }, HttpStatusCode.Created))
            .GetProperty("id").GetInt32();

        await Sende(HttpMethod.Post, $"/mitglieder/{mitgliedId}/instrumentenzuordnungen",
            new { vortragsartId, instrumententypId, stimme }, HttpStatusCode.Created);

        var zusageId = (await Sende(HttpMethod.Post, $"/termine/{terminId}/zusagen",
            new { mitgliedId }, HttpStatusCode.Created)).GetProperty("id").GetInt32();

        if (status != ZusageStatus.OFFEN)
            await Sende(HttpMethod.Patch, $"/zusagen/{zusageId}", new { status = status.ToString() }, HttpStatusCode.OK);

        return mitgliedId;
    }

    private static JsonElement Zeile(JsonElement besetzung, int instrumententypId, int stimme) =>
        besetzung.GetProperty("zeilen").EnumerateArray().Single(z =>
            z.GetProperty("instrumententypId").GetInt32() == instrumententypId
            && z.GetProperty("stimme").GetInt32() == stimme);

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/termine/1/besetzung");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Als_Mitglied_liefert_403()
    {
        var token = await Rollen.Token(client, adminToken, "mitglied-besetzung@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/termine/1/besetzung", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Unbekannter_Termin_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Get, "/termine/999999/besetzung", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// Ohne Vortragsart an der Terminart wird NICHT geraten und NICHT ueber alle
    /// Vortragsarten summiert - es kommt gar nichts zurueck, obwohl der Termin sehr wohl
    /// eine Mindestbesetzung UND zugesagte Spieler hat.
    [Test]
    public async Task Terminart_ohne_Vortragsart_liefert_leere_Uebersicht()
    {
        var terminId = await NeuerTermin("Ohne Vortragsart", terminartOhneId);
        await Spieler("Ohne1", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);

        var besetzung = await Hole($"/termine/{terminId}/besetzung");

        Assert.Multiple(() =>
        {
            Assert.That(besetzung.GetProperty("vortragsartId").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(besetzung.GetProperty("vortragsart").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(besetzung.GetProperty("zeilen").GetArrayLength(), Is.EqualTo(0));
        });
    }

    /// Die drei Spalten kommen aus drei verschiedenen Zusagestaenden - haette der Server
    /// alle gleich gezaehlt, waeren hier drei gleiche Zahlen zu sehen.
    [Test]
    public async Task Zaehlt_Zusagen_Absagen_und_Unbeantwortetes_getrennt()
    {
        var terminId = await NeuerTermin("Drei Staende", terminartMitId);
        await Spieler("Ja", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("Nein", marschId, floeteId, 1, terminId, ZusageStatus.ABGESAGT);
        await Spieler("Offen", marschId, floeteId, 1, terminId, ZusageStatus.OFFEN);

        var besetzung = await Hole($"/termine/{terminId}/besetzung");
        var zeile = Zeile(besetzung, floeteId, 1);

        Assert.Multiple(() =>
        {
            Assert.That(besetzung.GetProperty("vortragsartId").GetInt32(), Is.EqualTo(marschId));
            Assert.That(besetzung.GetProperty("vortragsart").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(zeile.GetProperty("instrumententyp").GetString(), Is.EqualTo("Floete-Be"));
            Assert.That(zeile.GetProperty("zugesagt").GetInt32(), Is.EqualTo(1));
            Assert.That(zeile.GetProperty("abgesagt").GetInt32(), Is.EqualTo(1));
            Assert.That(zeile.GetProperty("nichtBeantwortet").GetInt32(), Is.EqualTo(1));
            // Die Mindestanzahl kommt vom Termin (aus der Terminart uebernommen), nicht aus
            // der Zaehlung.
            Assert.That(zeile.GetProperty("mindestanzahl").GetInt32(), Is.EqualTo(3));
            Assert.That(zeile.GetProperty("unterbesetzt").GetBoolean(), Is.True);
        });
    }

    /// Der Kern der ganzen Aenderung: Eine Zuordnung zur FALSCHEN Vortragsart zaehlt nicht
    /// mit, obwohl das Mitglied zugesagt hat und dasselbe Instrument spielt. Ohne diese
    /// Trennung zaehlte eine Person so oft, wie sie Vortragsarten hat.
    [Test]
    public async Task Zuordnung_einer_anderen_Vortragsart_zaehlt_nicht_mit()
    {
        var terminId = await NeuerTermin("Fremde Vortragsart", terminartMitId);
        await Spieler("Marschspieler", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("Konzertspieler", konzertId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);

        var zeile = Zeile(await Hole($"/termine/{terminId}/besetzung"), floeteId, 1);

        Assert.That(zeile.GetProperty("zugesagt").GetInt32(), Is.EqualTo(1),
            "der Konzert-Zuordnung darf ein Marsch-Termin nicht mitzaehlen");
    }

    /// Ein Mitglied ohne JEDE Zuordnung fuer diese Vortragsart taucht in keiner Zeile auf -
    /// es ist nicht bekannt, welches Instrument es hier spielen wuerde. Geprueft ueber die
    /// Summe aller drei Spalten: Sie darf durch den Zusatzmann nicht steigen.
    [Test]
    public async Task Mitglied_ohne_Zuordnung_erscheint_in_keiner_Zeile()
    {
        var terminId = await NeuerTermin("Ohne Zuordnung", terminartMitId);
        await Spieler("MitZuordnung", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);

        var mitgliedId = (await Sende(HttpMethod.Post, "/mitglieder",
            new { vorname = "Be", nachname = "OhneZuordnung", mitgliedsstatusId }, HttpStatusCode.Created))
            .GetProperty("id").GetInt32();
        await Sende(HttpMethod.Post, $"/termine/{terminId}/zusagen", new { mitgliedId }, HttpStatusCode.Created);

        var besetzung = await Hole($"/termine/{terminId}/besetzung");
        var summe = besetzung.GetProperty("zeilen").EnumerateArray()
            .Sum(z => z.GetProperty("zugesagt").GetInt32() + z.GetProperty("abgesagt").GetInt32()
                + z.GetProperty("nichtBeantwortet").GetInt32());

        Assert.That(summe, Is.EqualTo(1));
    }

    /// Eine Mindestbesetzung ohne einen einzigen zustaendigen Spieler muss SICHTBAR bleiben -
    /// gerade die ist ja unterbesetzt. Faende die Uebersicht ihre Zeilen nur ueber die
    /// Zuordnungen, fehlte diese hier ganz.
    [Test]
    public async Task Mindestbesetzung_ohne_Spieler_ergibt_eine_Zeile_mit_Nullen()
    {
        var terminartId = await NeueTerminart("Nurmindest-Be", marschId,
            [new { instrumententypId = trommelId, stimme = 2, anzahl = 4 }]);
        var terminId = await NeuerTermin("Nur Mindestbesetzung", terminartId);

        var zeile = Zeile(await Hole($"/termine/{terminId}/besetzung"), trommelId, 2);

        Assert.Multiple(() =>
        {
            Assert.That(zeile.GetProperty("instrumententyp").GetString(), Is.EqualTo("Trommel-Be"));
            Assert.That(zeile.GetProperty("zugesagt").GetInt32(), Is.EqualTo(0));
            Assert.That(zeile.GetProperty("mindestanzahl").GetInt32(), Is.EqualTo(4));
            Assert.That(zeile.GetProperty("unterbesetzt").GetBoolean(), Is.True);
        });
    }

    /// Das Gegenstueck: genug Zusagen, also NICHT unterbesetzt. Ohne diesen Fall belegte
    /// kein Test, dass `unterbesetzt` ueberhaupt an der Zahl haengt und nicht einfach immer
    /// `true` ist.
    [Test]
    public async Task Erfuellte_Mindestanzahl_ist_nicht_unterbesetzt()
    {
        var terminartId = await NeueTerminart("Erfuellt-Be", marschId,
            [new { instrumententypId = floeteId, stimme = 1, anzahl = 2 }]);
        var terminId = await NeuerTermin("Erfuellt", terminartId);
        await Spieler("Erf1", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("Erf2", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);

        var zeile = Zeile(await Hole($"/termine/{terminId}/besetzung"), floeteId, 1);

        Assert.Multiple(() =>
        {
            Assert.That(zeile.GetProperty("zugesagt").GetInt32(), Is.EqualTo(2));
            Assert.That(zeile.GetProperty("unterbesetzt").GetBoolean(), Is.False);
        });
    }

    /// Ohne hinterlegte Mindestanzahl gibt es nichts zu unterschreiten - die Zeile steht
    /// trotzdem da, aber ohne Referenzzahl und ohne Warnung.
    [Test]
    public async Task Ohne_Mindestanzahl_bleibt_die_Zeile_ohne_Warnung()
    {
        var terminartId = await NeueTerminart("Ohnemindest-Be", marschId, []);
        var terminId = await NeuerTermin("Ohne Mindestanzahl", terminartId);
        await Spieler("Ohne", marschId, trommelId, 3, terminId, ZusageStatus.OFFEN);

        var zeile = Zeile(await Hole($"/termine/{terminId}/besetzung"), trommelId, 3);

        Assert.Multiple(() =>
        {
            Assert.That(zeile.GetProperty("mindestanzahl").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(zeile.GetProperty("nichtBeantwortet").GetInt32(), Is.EqualTo(1));
            Assert.That(zeile.GetProperty("unterbesetzt").GetBoolean(), Is.False);
        });
    }

    /// Verschiedene Stimmen desselben Instruments sind verschiedene Zeilen - sonst zaehlte
    /// die 1. Stimme die Zusagen der 2. mit.
    [Test]
    public async Task Stimmen_werden_getrennt_gezaehlt()
    {
        var terminartId = await NeueTerminart("Stimmen-Be", marschId, []);
        var terminId = await NeuerTermin("Zwei Stimmen", terminartId);
        await Spieler("Erste", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("Zweite1", marschId, floeteId, 2, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("Zweite2", marschId, floeteId, 2, terminId, ZusageStatus.ZUGESAGT);

        var besetzung = await Hole($"/termine/{terminId}/besetzung");

        Assert.Multiple(() =>
        {
            Assert.That(Zeile(besetzung, floeteId, 1).GetProperty("zugesagt").GetInt32(), Is.EqualTo(1));
            Assert.That(Zeile(besetzung, floeteId, 2).GetProperty("zugesagt").GetInt32(), Is.EqualTo(2));
        });
    }

    // -- Die tatsaechliche Anwesenheit (Nutzer am 2026-09-20) ------------------------
    //
    // "Die Statistik unter dem Spieltermin soll auch die tatsaechliche Anwesenheit als
    // Spalte enthalten." Sie ist eine EIGENE Zahl neben den Zusagen: Wer zugesagt hat und
    // nicht kam, steht weiterhin unter "zugesagt" - genau deshalb ist die Gegenueber-
    // stellung ueberhaupt interessant.

    /// Die Anwesenheit haengt NICHT an der Zusage: Hier sagen zwei zu, aber nur einer kommt,
    /// und ein Abgesagter kommt trotzdem. Waere `anwesend` bloss eine andere Lesart von
    /// `zugesagt`, stuende hier 2 statt 2 - deshalb die krumme Verteilung.
    [Test]
    public async Task Zaehlt_die_tatsaechlich_Anwesenden_getrennt_von_den_Zusagen()
    {
        var terminId = await NeuerTermin("Mit Anwesenheit", terminartMitId);
        var kamAuch = await Spieler("Kam", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("KamNicht", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        var trotzAbsage = await Spieler("TrotzAbsage", marschId, floeteId, 1, terminId, ZusageStatus.ABGESAGT);

        await Sende(HttpMethod.Put, $"/termine/{terminId}/anwesenheit",
            new { mitgliedIds = new[] { kamAuch, trotzAbsage } }, HttpStatusCode.OK);

        var zeile = Zeile(await Hole($"/termine/{terminId}/besetzung"), floeteId, 1);

        Assert.Multiple(() =>
        {
            Assert.That(zeile.GetProperty("anwesend").GetInt32(), Is.EqualTo(2), "einer trotz Absage");
            // Die Zusagezahlen bleiben davon unberuehrt - zugesagt hat, wer zugesagt hat.
            Assert.That(zeile.GetProperty("zugesagt").GetInt32(), Is.EqualTo(2));
            Assert.That(zeile.GetProperty("abgesagt").GetInt32(), Is.EqualTo(1));
        });
    }

    /// Vor dem Termin ist niemand als anwesend vermerkt - dann steht dort 0 und kein
    /// Sonderfall.
    [Test]
    public async Task Ohne_erfasste_Anwesenheit_steht_null_in_der_Spalte()
    {
        var terminId = await NeuerTermin("Noch keine Anwesenheit", terminartMitId);
        await Spieler("Zusager", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);

        var zeile = Zeile(await Hole($"/termine/{terminId}/besetzung"), floeteId, 1);

        Assert.Multiple(() =>
        {
            Assert.That(zeile.GetProperty("anwesend").GetInt32(), Is.Zero);
            Assert.That(zeile.GetProperty("zugesagt").GetInt32(), Is.EqualTo(1));
        });
    }

    /// Die Anwesenheit wird derselben Zeile zugerechnet wie die Zusage - nicht einer
    /// beliebigen. Mit zwei Instrumententypen faellt auf, wenn sie ueber alle Zeilen
    /// gleich verteilt wuerde.
    [Test]
    public async Task Die_Anwesenheit_landet_in_der_Zeile_des_eigenen_Instruments()
    {
        var terminId = await NeuerTermin("Zwei Instrumente", terminartMitId);
        var floetist = await Spieler("Floetist", marschId, floeteId, 1, terminId, ZusageStatus.ZUGESAGT);
        await Spieler("Trommler", marschId, trommelId, 1, terminId, ZusageStatus.ZUGESAGT);

        await Sende(HttpMethod.Put, $"/termine/{terminId}/anwesenheit",
            new { mitgliedIds = new[] { floetist } }, HttpStatusCode.OK);

        var besetzung = await Hole($"/termine/{terminId}/besetzung");

        Assert.Multiple(() =>
        {
            Assert.That(Zeile(besetzung, floeteId, 1).GetProperty("anwesend").GetInt32(), Is.EqualTo(1));
            Assert.That(Zeile(besetzung, trommelId, 1).GetProperty("anwesend").GetInt32(), Is.Zero);
        });
    }
}
