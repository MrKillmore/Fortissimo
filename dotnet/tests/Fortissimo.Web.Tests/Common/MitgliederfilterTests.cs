using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// Der Filter entscheidet, wen die Verwaltung ueberhaupt zu sehen bekommt - ein Fehler hier
/// laesst Mitglieder verschwinden, ohne dass es auffaellt. Deshalb eine eigene Klasse mit
/// eigenen Tests, genau wie in der Vorlage (components/mitglieder/filter.ts).
public class MitgliederfilterTests
{
    private static readonly DateTime Heute = new(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc);

    private static MitgliedDto Mitglied(int id, DateTime? austritt = null, int statusId = 3,
        bool spieltermine = true, int? register = null, int? probenreihe = null) =>
        new(id, null, null, "Vorname", $"Nachname{id}", null, null, null, null, null, null, null,
            statusId, null, austritt, register, null,
            new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), spieltermine, true, null, null, null, false,
            [], probenreihe is { } p ? [new ProbenreiheZeileDto(id, p)] : []);

    /// Der Austrittstag selbst zaehlt noch zur Mitgliedschaft - wortgleich zu `istAktiv`
    /// in der Vorlage, die den Austritt auf 23:59:59.999 setzt, bevor sie vergleicht.
    [Test]
    public void Am_Tag_des_Austritts_gilt_ein_Mitglied_noch_als_aktiv()
    {
        Assert.That(Mitgliederfilter.IstAktiv(Mitglied(1, austritt: Heute), Heute), Is.True);
        Assert.That(Mitgliederfilter.IstAktiv(Mitglied(2, austritt: Heute.AddDays(-1)), Heute), Is.False);
        Assert.That(Mitgliederfilter.IstAktiv(Mitglied(3, austritt: Heute.AddDays(1)), Heute), Is.True);
        Assert.That(Mitgliederfilter.IstAktiv(Mitglied(4), Heute), Is.True, "Ohne Austrittsdatum immer aktiv.");
    }

    /// Der Austrittsfilter ist bei "passiv" noetig: Es gibt ausgetretene Mitglieder, die den
    /// Status "passiv" behalten haben - sie gehoeren nicht in die Liste der aktuellen passiven.
    [Test]
    public void Passiv_meint_aktiv_und_Status_passiv()
    {
        List<MitgliedDto> alle =
        [
            Mitglied(1, statusId: 7),
            Mitglied(2, statusId: 7, austritt: Heute.AddDays(-30)),
            Mitglied(3, statusId: 3),
        ];

        var gefiltert = Mitgliederfilter.Anwenden(alle, Mitgliederauswahl.Passive, 7, Heute).ToList();

        Assert.That(gefiltert.Select(m => m.Id), Is.EqualTo(new[] { 1 }));
    }

    /// Ohne konfigurierten Stammdatenwert "passiv" bleibt die Auswahl leer statt zu raten -
    /// wortgleiche Regel wie in der Vorlage.
    [Test]
    public void Ohne_Passiv_Status_bleibt_die_Auswahl_leer()
    {
        List<MitgliedDto> alle = [Mitglied(1, statusId: 7), Mitglied(2, statusId: 3)];

        Assert.That(Mitgliederfilter.Anwenden(alle, Mitgliederauswahl.Passive, null, Heute), Is.Empty);
    }

    [Test]
    public void Spieler_meint_aktiv_und_nimmt_an_Spielterminen_teil()
    {
        List<MitgliedDto> alle =
        [
            Mitglied(1),
            Mitglied(2, spieltermine: false),
            Mitglied(3, austritt: Heute.AddDays(-1)),
        ];

        var gefiltert = Mitgliederfilter.Anwenden(alle, Mitgliederauswahl.Spieler, 7, Heute).ToList();

        Assert.That(gefiltert.Select(m => m.Id), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void Alle_schraenkt_nichts_ein()
    {
        List<MitgliedDto> alle = [Mitglied(1), Mitglied(2, austritt: Heute.AddYears(-5), spieltermine: false)];

        Assert.That(Mitgliederfilter.Anwenden(alle, Mitgliederauswahl.Alle, 7, Heute).Count(), Is.EqualTo(2));
    }

    /// "Aktive" schraenkt nur auf nicht Ausgetretene ein - weder der Status noch die
    /// Teilnahme an Spielterminen spielt hier hinein. Ohne diesen Fall traefe eine
    /// Verwechslung von `Aktive` und `Spieler` keinen einzigen Test: In den anderen
    /// Faellen liefern beide zufaellig dieselbe Menge.
    [Test]
    public void Aktive_meint_nur_nicht_ausgetreten()
    {
        List<MitgliedDto> alle =
        [
            Mitglied(1, spieltermine: false, statusId: 7),
            Mitglied(2),
            Mitglied(3, austritt: Heute.AddDays(-1)),
        ];

        var gefiltert = Mitgliederfilter.Anwenden(alle, Mitgliederauswahl.Aktive, 7, Heute).ToList();

        Assert.That(gefiltert.Select(m => m.Id), Is.EqualTo(new[] { 1, 2 }));
    }

    /// Die Reihenfolge der Schalter ist die der Vorlage - "Aktive Spieler" steht an dritter
    /// Stelle und ist zugleich die Voreinstellung der Seite.
    [Test]
    public void Die_Reihenfolge_und_die_Beschriftungen_stimmen_mit_der_Vorlage_ueberein()
    {
        Assert.That(Mitgliederfilter.Reihenfolge.Select(Mitgliederfilter.Beschriftung),
            Is.EqualTo(new[] { "Aktive", "Passive", "Aktive Spieler", "Alle" }));
    }

    /// Die drei Schnellfilter der Empfaengerauswahl (Teilplan 4e, Aufgabe 3). Sie liefern
    /// IDS, nicht Mitglieder: Die Empfaengerauswahl haelt ihre Haken ueber die Id, und die
    /// aufrufende Seite loest sie gegen ihre eigene Liste auf.
    [Test]
    public void Ein_Registerfilter_nimmt_nur_aktive_Mitglieder_dieses_Registers()
    {
        MitgliedDto[] alle =
        [
            Mitglied(41, register: 62),
            Mitglied(42, register: 62, austritt: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            Mitglied(43, register: 61),
            Mitglied(44),
        ];

        Assert.That(Mitgliederfilter.NachRegister(alle, 62, Heute), Is.EqualTo(new[] { 41 }));
    }

    [Test]
    public void Ein_Probenreihenfilter_nimmt_nur_aktive_Mitglieder_dieser_Reihe()
    {
        MitgliedDto[] alle = [Mitglied(41, probenreihe: 71), Mitglied(42, probenreihe: 72), Mitglied(43, probenreihe: 71)];

        Assert.That(Mitgliederfilter.NachProbenreihe(alle, 71, Heute), Is.EqualTo(new[] { 41, 43 }));
    }

    [Test]
    public void Alle_Aktiven_laesst_die_Ausgetretenen_weg()
    {
        MitgliedDto[] alle =
            [Mitglied(41), Mitglied(42, austritt: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)), Mitglied(43)];

        Assert.That(Mitgliederfilter.Aktive(alle, Heute), Is.EqualTo(new[] { 41, 43 }));
    }
}
