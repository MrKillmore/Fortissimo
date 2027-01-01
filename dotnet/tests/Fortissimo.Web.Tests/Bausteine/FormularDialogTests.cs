using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Korrekturrunde 3 zu Aufgabe 7, Befund 2: `FormularDialog` wird im ganzen Projekt bislang
/// nur von `KontaktdatenDialog` benutzt - immer mit eigenem Model und `EditForm`-Feldern.
/// Die Zusage aus Aufgabe 4 ("ohne Formular und ohne Validierung, das ist Sache der
/// aufrufenden Seite") stand deshalb bis hierher nur als Kommentar im Code, nie als
/// gepruefter Pfad. Diese Klasse holt das nach: ein Dialog ganz ohne eigenes `EditForm`,
/// ohne eigenes Modell, ohne Validierung - nur `ChildContent` und `Speichern`,
/// wie ihn Plan 4 fuer einen ersten formularlosen Bestaetigungsdialog braucht.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class FormularDialogTests : BunitContext
{
    /// WICHTIG 9 der Abschlusspruefung, "Titel-Falle": Der Titel-String von
    /// `ShowAsync(string?, ...)` landete VOR dieser Korrektur nicht im sichtbaren Titel -
    /// `FormularDialog` rendert bis dahin ein eigenes `TitleContent` und verschluckte den
    /// von `ShowAsync` uebergebenen Titel damit stillschweigend (genau der Fehler, den
    /// `Profil.razor.cs` vor Korrekturrunde 3 zu Aufgabe 7 noch machte). Seit der Behebung
    /// hat `FormularDialog` kein eigenes `TitleContent` mehr - `MudDialog` rendert den
    /// `ShowAsync`-Titel von selbst, und genau das prueft dieser Test jetzt woertlich: Der
    /// **uebliche** Aufruf `ShowAsync(titel, parameter)` muss den Titel sichtbar zeigen.
    [Test]
    public async Task Zeigt_den_ueber_ShowAsync_uebergebenen_Titel()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var speichernAufgerufen = false;
        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Wirklich löschen?")) },
            { x => x.Speichern, () =>
                {
                    speichernAufgerufen = true;
                    return Task.FromResult(true);
                }
            },
        };

        var dialogRef = await dialogService.ShowAsync<FormularDialog>("Löschen", parameter);

        // Reiner Bestaetigungstext ohne jedes Eingabefeld - genau der Fall, fuer den
        // FormularDialog laut Aufgabe 4 auch ohne EditForm der aufrufenden Seite
        // funktionieren muss.
        Assert.That(provider.Markup, Does.Contain("Wirklich löschen?"));
        Assert.That(provider.Markup, Does.Contain("Löschen"));

        // Der "Speichern"-Knopf traegt Variant.Filled, "Abbrechen" nicht - eindeutig
        // unterscheidbar ueber die gerenderte CSS-Klasse.
        provider.Find("button.mud-button-filled").Click();

        var ergebnis = await dialogRef.Result;

        Assert.That(speichernAufgerufen, Is.True);
        Assert.That(ergebnis?.Canceled, Is.False);
    }

    /// Kein Test im ganzen Projekt hat bislang geprueft, dass Abbrechen nichts speichert -
    /// strukturell ist es abgesichert (der Abbrechen-Knopf ruft nur MudDialog.Cancel(), der
    /// Speichern-Knopf ist der einzige Submit-Ausloeser), aber eine kuenftige Aenderung an
    /// FormularDialog wuerde das lautlos brechen. Siehe Teilplan 4b, Aufgabe 5, "Zwei
    /// Vorgaben des Controllers".
    [Test]
    public async Task Abbrechen_speichert_nichts()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var speichernAufgerufen = false;
        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Wirklich löschen?")) },
            { x => x.Speichern, () =>
                {
                    speichernAufgerufen = true;
                    return Task.FromResult(true);
                }
            },
        };

        var dialogRef = await dialogService.ShowAsync<FormularDialog>("Löschen", parameter);

        // "Abbrechen" ist der einzige Knopf ohne Variant.Filled (siehe die Klasse
        // mud-button-filled im Test oben, der genau umgekehrt danach sucht).
        provider.FindAll("button").Single(b => b.TextContent.Trim() == "Abbrechen").Click();

        var ergebnis = await dialogRef.Result;

        Assert.That(speichernAufgerufen, Is.False);
        Assert.That(ergebnis?.Canceled, Is.True);
    }

    /// Befund B2 der Nachpruefung von 4c: `Required="true"` an einem MudTextField zeichnet
    /// den Stern, haelt aber nichts auf - der Dialog traegt weder `MudForm` noch
    /// `DataAnnotationsValidator`, `EditContext.Validate()` liefert also immer `true` und
    /// `OnValidSubmit` feuert immer. Die Vorlage sperrt stattdessen den Knopf
    /// (`disabled={!titel}`); `Pflichtfelder` traegt diese Regel hier an genau einer Stelle.
    ///
    /// Der Submit-Versuch ist der eigentliche Kern: Ein `&lt;form&gt;` laesst sich auch per
    /// Eingabetaste absenden, am gesperrten Knopf vorbei.
    [Test]
    public async Task Ein_leeres_Pflichtfeld_sperrt_das_Speichern()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var gerufen = 0;
        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.Class, "fs-probe" },
            { x => x.Pflichtfelder, new string?[] { "   " } },
            { x => x.Speichern, () =>
                {
                    gerufen++;
                    return Task.FromResult(true);
                }
            },
        };

        await dialogService.ShowAsync<FormularDialog>("Probe", parameter);

        Assert.That(provider.Find("form.fs-probe button[type=submit]").HasAttribute("disabled"), Is.True,
            "Leerraum ist kein Inhalt - der Knopf bleibt gesperrt.");

        provider.Find("form.fs-probe").Submit();

        Assert.That(gerufen, Is.Zero, "Auch die Eingabetaste darf am gesperrten Knopf vorbei nichts absenden.");
    }

    /// Die Gegenprobe, ohne die der Test oben nichts belegt: gefuellt, also klickbar - und
    /// ein Submit kommt durch. Sonst waere ein `Disabled="true"` ohne jede Bedingung gruen.
    [Test]
    public async Task Ein_gefuelltes_Pflichtfeld_gibt_das_Speichern_frei()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var gerufen = 0;
        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.Class, "fs-probe" },
            { x => x.Pflichtfelder, new string?[] { "Tuba" } },
            { x => x.Speichern, () =>
                {
                    gerufen++;
                    return Task.FromResult(true);
                }
            },
        };

        await dialogService.ShowAsync<FormularDialog>("Probe", parameter);

        Assert.That(provider.Find("form.fs-probe button[type=submit]").HasAttribute("disabled"), Is.False);

        provider.Find("form.fs-probe").Submit();

        Assert.That(gerufen, Is.EqualTo(1));
    }

    /// Befund B2 der Handpruefung: `FormularDialog` schrieb seine Knopfaufschrift fest, obwohl
    /// das Schwesterstueck `FormularSeite` seit jeher `SpeichernText` kennt. Jede
    /// Loeschrueckfrage bestaetigte man dadurch mit "SPEICHERN". Hier die beiden Haelften:
    /// die Vorgabe bleibt "Speichern" (die bestehenden Dialoge duerfen sich nicht aendern) ...
    [Test]
    public async Task Ohne_SpeichernText_heisst_der_Knopf_weiterhin_Speichern()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.Class, "fs-probe" },
            { x => x.Speichern, () => Task.FromResult(true) },
        };

        await dialogService.ShowAsync<FormularDialog>("Probe", parameter);

        var knopf = provider.Find("form.fs-probe button[type=submit]");
        Assert.Multiple(() =>
        {
            Assert.That(knopf.TextContent.Trim(), Is.EqualTo("Speichern"));
            Assert.That(knopf.ClassList, Does.Contain("mud-button-filled-primary"));
        });
    }

    /// ... und `SpeichernText`/`Zerstoererisch` setzen Aufschrift und Farbe.
    [Test]
    public async Task SpeichernText_und_Zerstoererisch_schlagen_auf_den_Knopf_durch()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.Class, "fs-probe" },
            { x => x.SpeichernText, "Löschen" },
            { x => x.Zerstoererisch, true },
            { x => x.Speichern, () => Task.FromResult(true) },
        };

        await dialogService.ShowAsync<FormularDialog>("Probe", parameter);

        var knopf = provider.Find("form.fs-probe button[type=submit]");
        Assert.Multiple(() =>
        {
            Assert.That(knopf.TextContent.Trim(), Is.EqualTo("Löschen"));
            Assert.That(knopf.ClassList, Does.Contain("mud-button-filled-error"));
        });
    }

    /// Ohne `Pflichtfelder` bleibt alles wie bisher - die bestehenden Dialoge ohne
    /// Pflichtfeld duerfen durch die Erweiterung nicht gesperrt werden.
    [Test]
    public async Task Ohne_Pflichtfelder_bleibt_der_Knopf_klickbar()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var provider = Render<MudDialogProvider>();
        var dialogService = Services.GetRequiredService<IDialogService>();

        var parameter = new DialogParameters<FormularDialog>
        {
            { x => x.Class, "fs-probe" },
            { x => x.Speichern, () => Task.FromResult(true) },
        };

        await dialogService.ShowAsync<FormularDialog>("Probe", parameter);

        Assert.That(provider.Find("form.fs-probe button[type=submit]").HasAttribute("disabled"), Is.False);
    }
}
