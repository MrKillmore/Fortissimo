using System.Reflection;
using Fortissimo.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Tests.Api;

/// Jeder Controller trifft eine **bewusste** Rollenentscheidung.
///
/// Der globale `AuthorizeFilter` (`Program.cs`) faengt "gar nicht angemeldet" ab - ein
/// Controller ohne `Roles=` stuende damit aber jeder Rolle offen, einschliesslich
/// `MITGLIED` und `ZUSCHAUER`. Heute ist das lueckenlos; morgen nicht notwendig, denn
/// nichts erzwingt es. Genau diese Luecke benennt das Codereview vom 2026-09-18 neben
/// Befund B3.
///
/// Die Pruefung ist bewusst **keine** Forderung nach `Roles=` an jedem Controller: Vier
/// Controller sind fuer jeden Angemeldeten da, und das ist richtig. Sie stehen namentlich
/// in `OhneRollenbeschraenkung` - wer einen fuenften baut, muss ihn dort eintragen und
/// dabei begruenden, statt die Entscheidung unbemerkt auszulassen.
public class RollenentscheidungTests
{
    /// Fuer jeden Angemeldeten, mit Grund. Kein Eintrag ohne Satz dahinter.
    private static readonly Dictionary<string, string> OhneRollenbeschraenkung = new()
    {
        ["StammdatenController"] = "Nachschlagelisten fuellen auch die Auswahlfelder des Mitgliederbereichs.",
        ["VereinsdatenController"] = "Briefkopf und Vereinsname stehen in jeder Ansicht.",
        ["PushController"] = "Jeder meldet sein eigenes Geraet an, nicht die Verwaltung fuer ihn.",
        ["MeinController"] = "Das ist der Mitgliederbereich - er gehoert dem Angemeldeten selbst.",
        ["AuthController"] = "Anmelden und Abmelden kann niemand mit einer Rolle bedingen.",
    };

    /// Ohne Anmeldung erreichbar - jeder mit Begruendung am Controller selbst.
    private static readonly HashSet<string> Anonym =
        ["ZusageAntwortController", "HealthController", "VersionController"];

    [Test]
    public void Jeder_Controller_trifft_eine_bewusste_Rollenentscheidung()
    {
        var controller = typeof(Rollen).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .OrderBy(t => t.Name).ToList();

        Assert.That(controller, Is.Not.Empty, "Ohne Controller prueft dieser Test nichts.");

        var unentschieden = new List<string>();
        foreach (var t in controller)
        {
            if (Anonym.Contains(t.Name)) continue;
            if (OhneRollenbeschraenkung.ContainsKey(t.Name)) continue;

            var rollen = t.GetCustomAttribute<AuthorizeAttribute>()?.Roles;
            if (string.IsNullOrWhiteSpace(rollen))
                unentschieden.Add(t.Name);
        }

        Assert.That(unentschieden, Is.Empty,
            "Diese Controller stehen jeder Rolle offen, auch MITGLIED und ZUSCHAUER. Entweder "
            + "`Roles = Rollen.…` setzen, oder - wenn das gewollt ist - mit Begruendung in "
            + "`OhneRollenbeschraenkung` eintragen:\n  " + string.Join("\n  ", unentschieden));
    }

    /// Die Gegenrichtung: Ein Name, der in einer der beiden Listen steht, aber keinen
    /// Controller mehr bezeichnet, ist eine Ausnahme, die niemand mehr braucht - und die
    /// beim naechsten gleichnamigen Controller stillschweigend wieder greifen wuerde.
    [Test]
    public void Keine_Ausnahme_ohne_Controller()
    {
        var namen = typeof(Rollen).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .Select(t => t.Name).ToHashSet();

        var verwaist = OhneRollenbeschraenkung.Keys.Concat(Anonym)
            .Where(n => !namen.Contains(n)).ToList();

        Assert.That(verwaist, Is.Empty, "Ausnahmen ohne Controller: " + string.Join(", ", verwaist));
    }
}
