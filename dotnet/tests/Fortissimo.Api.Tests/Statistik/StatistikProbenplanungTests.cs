using Fortissimo.Api.Statistik;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Tests.Statistik;

/// Portiert backend/src/statistik/statistik-probenplanung.spec.ts gegen die reine
/// Funktion StatistikProbenplanung.Berechnen.
public class StatistikProbenplanungTests
{
    [Test]
    public void Berechnet_stattfindend_ausgefallen_Ausfallquote_je_Probenreihe()
    {
        var probenreihen = new List<ProbenreiheStatistikEingabe>
        {
            new(1, "Hauptprobe",
            [
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 1), new HashSet<int>()),
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 8), new HashSet<int>()),
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.AUSGEFALLEN, new DateTime(2026, 1, 15), new HashSet<int>()),
            ]),
        };

        var result = StatistikProbenplanung.Berechnen(probenreihen, []);

        Assert.That(result.JeProbenreihe, Is.EqualTo(new List<ProbenreiheStatistikEintrag>
        {
            new(1, "Hauptprobe", 2, 1, 1.0 / 3),
        }));
    }

    [Test]
    public void Liefert_Ausfallquote_null_wenn_eine_Probenreihe_noch_keine_Einzelproben_hat()
    {
        var probenreihen = new List<ProbenreiheStatistikEingabe> { new(1, "Neu", []) };

        var result = StatistikProbenplanung.Berechnen(probenreihen, []);

        Assert.That(result.JeProbenreihe, Is.EqualTo(new List<ProbenreiheStatistikEintrag> { new(1, "Neu", 0, 0, null) }));
    }

    [Test]
    public void Berechnet_die_Anwesenheitsquote_je_Mitglied_nur_gegen_die_eigene_Probenreihe()
    {
        var probenreihen = new List<ProbenreiheStatistikEingabe>
        {
            new(1, "Hauptprobe",
            [
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 1), new HashSet<int> { 5 }),
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 8), new HashSet<int>()),
            ]),
            new(2, "Anfängerprobe", [new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 1), new HashSet<int>())]),
        };
        var mitglieder = new List<MitgliedProbenplanungEingabe> { new(5, "Anna Muster", [1], false, true) };

        var result = StatistikProbenplanung.Berechnen(probenreihen, mitglieder);

        Assert.That(result.AnwesenheitsquoteJeMitglied, Is.EqualTo(new List<MitgliedProbenQuoteEintrag>
        {
            new(5, "Anna Muster", 1, "Hauptprobe", 2, 1, 0.5),
        }));
    }

    [Test]
    public void Berechnet_die_Ausbilder_Verguetung_nur_fuer_Ausbilder_gruppiert_nach_Jahr()
    {
        var probenreihen = new List<ProbenreiheStatistikEingabe>
        {
            new(1, "Hauptprobe",
            [
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2025, 1, 1), new HashSet<int> { 9 }),
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 1), new HashSet<int> { 9 }),
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 2, 1), new HashSet<int>()),
                new EinzelprobeStatistikEingabe(EinzelprobeStatus.AUSGEFALLEN, new DateTime(2026, 3, 1), new HashSet<int>()),
            ]),
        };
        var mitglieder = new List<MitgliedProbenplanungEingabe> { new(9, "Karl Leiter", [1], true, true) };

        var result = StatistikProbenplanung.Berechnen(probenreihen, mitglieder);

        Assert.That(result.AusbilderVerguetung, Has.Count.EqualTo(1));
        Assert.That(result.AusbilderVerguetung[0].MitgliedId, Is.EqualTo(9));
        Assert.That(result.AusbilderVerguetung[0].Name, Is.EqualTo("Karl Leiter"));
        Assert.That(result.AusbilderVerguetung[0].JeJahr, Is.EqualTo(new List<JahresAnwesendEintrag> { new(2025, 1), new(2026, 1) }));
    }

    [Test]
    public void Schliesst_ausgetretene_Mitglieder_von_der_Anwesenheitsquote_aus_aber_nicht_von_der_Ausbilder_Verguetung()
    {
        var probenreihen = new List<ProbenreiheStatistikEingabe>
        {
            new(1, "Hauptprobe", [new EinzelprobeStatistikEingabe(EinzelprobeStatus.STATTFINDEND, new DateTime(2026, 1, 1), new HashSet<int> { 9 })]),
        };
        var mitglieder = new List<MitgliedProbenplanungEingabe> { new(9, "Karl Leiter", [1], true, false) };

        var result = StatistikProbenplanung.Berechnen(probenreihen, mitglieder);

        Assert.That(result.AnwesenheitsquoteJeMitglied, Is.Empty);
        Assert.That(result.AusbilderVerguetung, Has.Count.EqualTo(1));
        Assert.That(result.AusbilderVerguetung[0].MitgliedId, Is.EqualTo(9));
        Assert.That(result.AusbilderVerguetung[0].JeJahr, Is.EqualTo(new List<JahresAnwesendEintrag> { new(2026, 1) }));
    }
}
