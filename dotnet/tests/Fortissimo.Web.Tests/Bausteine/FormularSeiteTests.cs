using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Fehler eines gescheiterten Speicherversuchs - an einer Stelle, mit `role="alert"`.
///
/// Bis v3.1.26 schrieb jedes der fuenfzehn Formulare ihn selbst; `role="alert"` trug dabei
/// genau eines, ein Vorleseprogramm schwieg also in vierzehn Formularen zu einem
/// gescheiterten Speichern (Befund O-8 des Codereviews vom 2026-09-18). Seither rendert
/// `FormularSeite` ihn - und dieser Test haelt beides fest: dass die Meldung **nach** dem
/// Speichern erscheint und dass sie angesagt wird.
///
/// Der zweite Teil ist kein Schmuck: Ein Wertparameter (`string? Fehler`) besteht die erste
/// Haelfte NICHT. Er wird nur neu gesetzt, wenn die aufrufende Komponente rendert, und
/// keines der Formulare tut das nach dem Speichern. Deshalb ist der Parameter eine Abfrage
/// (`Func&lt;string?&gt;`) - siehe die Begruendung an ihm.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class FormularSeiteTests : BunitContext
{
    [Test]
    public void Ein_gescheitertes_Speichern_steht_angesagt_im_Formular()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;

        // Genau die Bauart der fuenfzehn Formulare: ein Feld, das `Speichern` setzt,
        // und ein Aufruf, der es als Abfrage weiterreicht. KEIN StateHasChanged -
        // das ist der Punkt.
        string? fehler = null;

        var seite = Render<FormularSeite>(p => p
            .Add(x => x.Zurueck, "/irgendwohin")
            .Add(x => x.Fehler, () => fehler)
            .Add(x => x.Speichern, () =>
            {
                fehler = "Der Gegenstand ist schon ausgegeben.";
                return Task.FromResult(false);
            })
            .Add(x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Felder"))));

        Assert.That(seite.Markup, Does.Not.Contain("Der Gegenstand ist schon ausgegeben."),
            "Vor dem Speichern gibt es nichts zu melden.");

        seite.Find("form").Submit();

        Assert.Multiple(() =>
        {
            Assert.That(seite.Markup, Does.Contain("Der Gegenstand ist schon ausgegeben."));
            Assert.That(seite.Find("div[role='alert']").TextContent.Trim(),
                Is.EqualTo("Der Gegenstand ist schon ausgegeben."),
                "Ohne role=\"alert\" liest ein Vorleseprogramm die Meldung nicht vor.");
        });
    }

    /// Die Gegenprobe zum ersten Test: Geht das Speichern durch, steht nichts da.
    [Test]
    public void Ein_gegluecktes_Speichern_meldet_nichts()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;

        string? fehler = null;
        var seite = Render<FormularSeite>(p => p
            .Add(x => x.Zurueck, "/irgendwohin")
            .Add(x => x.Fehler, () => fehler)
            .Add(x => x.Speichern, () => Task.FromResult(true)));

        seite.Find("form").Submit();

        Assert.That(seite.FindAll("div[role='alert']"), Is.Empty);
    }

    // --- Der Rückweg oben (Nutzer am 2026-09-19) ---
    //
    // "Alle Formulare müssen den 'zurück zur Liste' Pfeil bekommen." Er sitzt in
    // `FormularSeite`, damit ihn zwölf Formulare auf einen Schlag tragen - und überall an
    // derselben Stelle.

    private IRenderedComponent<FormularSeite> Gerendert(Action<ComponentParameterCollectionBuilder<FormularSeite>>? mehr = null)
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
        return Render<FormularSeite>(p =>
        {
            p.Add(x => x.Zurueck, "/mitglieder");
            p.Add(x => x.Speichern, () => Task.FromResult(true));
            p.Add(x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Felder")));
            mehr?.Invoke(p);
        });
    }

    [Test]
    public void Der_Rueckweg_steht_oben_und_fuehrt_zur_Liste()
    {
        var seite = Gerendert();

        var pfeil = seite.Find("a.fs-zur-liste");
        Assert.That(pfeil.GetAttribute("href"), Is.EqualTo("/mitglieder"));
        Assert.That(pfeil.TextContent, Does.Contain("Zur Liste"));
    }

    /// Ein echter Verweis, kein Knopf mit Klickbehandlung - nur so ist er per Tabulator
    /// erreichbar und lässt sich in einem neuen Reiter öffnen (Lehre 4 aus Plan 3).
    [Test]
    public void Der_Rueckweg_ist_ein_echter_Verweis()
    {
        var seite = Gerendert();

        Assert.That(seite.Find("a.fs-zur-liste").TagName, Is.EqualTo("A"));
    }

    /// Wo das Ziel keine Liste ist - der Dateibrowser kommt aus einem Reiter, die Kundenpost
    /// aus einem Termin -, setzt die Seite eine eigene Aufschrift.
    [Test]
    public void Die_Aufschrift_laesst_sich_setzen()
    {
        var seite = Gerendert(p => p.Add(x => x.RueckwegText, "Zurück zum Termin"));

        Assert.That(seite.Find("a.fs-zur-liste").TextContent, Does.Contain("Zurück zum Termin"));
    }

    /// Formulare, die in einem Reiter stecken, tragen den Rückweg auf der Seite darüber -
    /// ein zweiter im Formular wäre derselbe Weg zweimal (TerminFormular).
    [Test]
    public void OhneRueckweg_laesst_den_Pfeil_weg()
    {
        var seite = Gerendert(p => p.Add(x => x.OhneRueckweg, true));

        Assert.That(seite.FindAll("a.fs-zur-liste"), Is.Empty);
    }
}
