using Fortissimo.Api.Common;

namespace Fortissimo.Api.Tests.Common;

/// Portiert die Fachregeln aus backend/src/common/antwortfrist.ts (kein eigenes
/// *.spec.ts dort - die Regeln stehen in dessen Doc-Kommentaren und werden ueber
/// zusage-antwort.service.spec.ts geprueft, siehe ZusageAntwortControllerTests).
///
/// Die beiden DST-Tests unten (Winter/Sommer) sind bewusst ausgewaehlt: sie wuerden
/// unter einer Berechnung ohne Europe/Berlin (z. B. rohes UTC-Tagesende, oder eine feste
/// Verschiebung statt echter DST) ein anderes - und falsches - Ergebnis liefern. Sie
/// belegen damit, dass Antwortfrist.Ende tatsaechlich in Europe/Berlin rechnet, nicht
/// nur zufaellig dasselbe Ergebnis wie UTC liefert.
public class AntwortfristTests
{
    [Test]
    public void Stichtag_nimmt_das_Zusage_Ablaufdatum_wenn_gesetzt()
    {
        var datum = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var ablauf = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Antwortfrist.Stichtag(datum, ablauf), Is.EqualTo(ablauf));
    }

    [Test]
    public void Stichtag_faellt_ohne_Zusage_Ablaufdatum_auf_das_Termindatum_zurueck()
    {
        var datum = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Antwortfrist.Stichtag(datum, null), Is.EqualTo(datum));
    }

    [Test]
    public void Stichtag_liefert_das_rohe_Datum_unveraendert_fuer_die_Anzeige()
    {
        // Ende() normalisiert auf 23:59:59.999 - Stichtag() darf das NICHT tun, sonst
        // verschiebt eine lokale Datumsformatierung im Browser das Datum (siehe
        // Doc-Kommentar von Antwortfrist.Stichtag).
        var ablauf = new DateTime(2026, 3, 12, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Antwortfrist.Stichtag(new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), ablauf), Is.EqualTo(ablauf));
    }

    // Winter (CET, UTC+1): der 1. November 00:00 UTC liegt in Berlin bereits am 1.
    // November 01:00 - Tagesende ist 2026-11-01T22:59:59.999Z. Eine Berechnung, die
    // stattdessen einfach 23:59:59.999 UTC auf den rohen Stichtag drauflegt, ergaebe
    // 2026-11-01T23:59:59.999Z - eine volle Stunde spaeter - und wuerde den Vergleich
    // unten falsch herum entscheiden.
    [Test]
    public void Ende_normalisiert_im_Winter_auf_das_Tagesende_in_Berlin_MEZ()
    {
        var ablauf = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var ende = Antwortfrist.Ende(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), ablauf);

        Assert.That(ende, Is.EqualTo(new DateTime(2026, 11, 1, 22, 59, 59, 999, DateTimeKind.Utc)));

        var kurzVorher = new DateTime(2026, 11, 1, 22, 0, 0, DateTimeKind.Utc);
        var kurzNachher = new DateTime(2026, 11, 1, 23, 30, 0, DateTimeKind.Utc);
        Assert.That(ende >= kurzVorher, Is.True, "22:00 UTC liegt in Berlin noch vor Tagesende (23:59 MEZ)");
        Assert.That(ende < kurzNachher, Is.True, "23:30 UTC liegt in Berlin schon nach Tagesende (22:59 UTC = 23:59 MEZ)");
    }

    // Sommer (CEST, UTC+2): der 1. Juli 00:00 UTC liegt in Berlin bereits am 1. Juli
    // 02:00 - Tagesende ist 2026-07-01T21:59:59.999Z, zwei Stunden vor Mitternacht UTC.
    // Eine feste "+1"-Verschiebung (statt echter DST-Berechnung) traefe hier daneben.
    [Test]
    public void Ende_normalisiert_im_Sommer_auf_das_Tagesende_in_Berlin_MESZ()
    {
        var ablauf = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        var ende = Antwortfrist.Ende(new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), ablauf);

        Assert.That(ende, Is.EqualTo(new DateTime(2026, 7, 1, 21, 59, 59, 999, DateTimeKind.Utc)));

        var kurzVorher = new DateTime(2026, 7, 1, 21, 0, 0, DateTimeKind.Utc);
        var kurzNachher = new DateTime(2026, 7, 1, 22, 30, 0, DateTimeKind.Utc);
        Assert.That(ende >= kurzVorher, Is.True, "21:00 UTC liegt in Berlin noch vor Tagesende (23:59 MESZ)");
        Assert.That(ende < kurzNachher, Is.True, "22:30 UTC liegt in Berlin schon nach Tagesende (21:59 UTC = 23:59 MESZ)");
    }

    [Test]
    public void Ende_faellt_ohne_Zusage_Ablaufdatum_auf_das_Termindatum_zurueck()
    {
        var datum = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.That(Antwortfrist.Ende(datum, null), Is.EqualTo(new DateTime(2026, 11, 1, 22, 59, 59, 999, DateTimeKind.Utc)));
    }

    // Entspricht zusage-antwort.service.spec.ts: "laesst die Antwort am Fristtag selbst
    // noch zu" - jetzt = 2026-08-28T07:00:00 Ortszeit (Sommerzeit) liegt klar vor dem
    // MESZ-Tagesende desselben Kalendertags.
    [Test]
    public void Antwort_am_Fristtag_selbst_ist_noch_moeglich()
    {
        var ablauf = new DateTime(2026, 8, 28, 0, 0, 0, DateTimeKind.Utc);
        var ende = Antwortfrist.Ende(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), ablauf);
        var jetzt = new DateTime(2026, 8, 28, 5, 0, 0, DateTimeKind.Utc); // 07:00 MESZ
        Assert.That(ende >= jetzt, Is.True);
    }

    [Test]
    public void Nach_Ablauf_der_Frist_ist_keine_Antwort_mehr_moeglich()
    {
        var ablauf = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc);
        var ende = Antwortfrist.Ende(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), ablauf);
        var jetzt = new DateTime(2026, 8, 28, 5, 0, 0, DateTimeKind.Utc);
        Assert.That(ende >= jetzt, Is.False);
    }
}
