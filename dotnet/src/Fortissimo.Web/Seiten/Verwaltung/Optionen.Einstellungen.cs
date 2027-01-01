using Fortissimo.Shared.Json;
using Fortissimo.Shared.Optionen;
using Fortissimo.Shared.Vereinsdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Optionen
{
    /// <summary>The input fields of the anniversary years; an empty field is <see langword="null"/>.</summary>
    private readonly int?[] jahre = new int?[Jubilaeumsregel.Anzahl];

    /// <summary>Gets the message about the entered years, or <see langword="null"/> if they are valid.</summary>
    private string? JahreFehler => Jubilaeumsregel.Fehler(EingegebeneJahre());

    private List<int> EingegebeneJahre() => [.. jahre.OfType<int>()];

    /// <summary>Fills the year fields from the saved options.</summary>
    /// <param name="optionen">The saved options.</param>
    private void JahreVorbelegen(OptionenDto optionen)
    {
        for (var i = 0; i < jahre.Length; i++)
            jahre[i] = i < optionen.Jubilaeumsjahre.Count ? optionen.Jubilaeumsjahre[i] : null;
    }

    /// <summary>Saves the anniversary years.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task OptionenSpeichern()
    {
        if (!istAdmin || JahreFehler is not null) return;
        await Speichern(
            async () => JahreVorbelegen(await Api.OptionenAendern(new UpdateOptionenDto(EingegebeneJahre()))),
            "Optionen gespeichert.", "Die Optionen konnten nicht gespeichert werden.");
    }

    /// <summary>Saves only the footer, so that unsaved input on other tabs stays untouched.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task FusszeileSpeichern()
    {
        if (!istAdmin || daten is not { } d) return;
        await Speichern(
            async () =>
            {
                daten = await Api.VereinsdatenAendern(new UpdateVereinsdatenDto
                {
                    Druckfusszeile = FeldEingabe.Geaendert(druckfusszeile, d.Druckfusszeile),
                });
                druckfusszeile = daten.Druckfusszeile ?? "";
            },
            "Fußzeile gespeichert.", "Die Fußzeile konnte nicht gespeichert werden.");
    }

    /// <summary>Runs a save operation, locks the buttons meanwhile and reports the outcome.</summary>
    /// <param name="vorgang">The save operation.</param>
    /// <param name="erfolg">The message after success.</param>
    /// <param name="fehlschlag">The message if the server gives no message of its own.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task Speichern(Func<Task> vorgang, string erfolg, string fehlschlag)
    {
        speichert = true;
        try
        {
            await vorgang();
            Rueckmeldung.Erfolg(erfolg);
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler(fehlschlag);
        }
        finally
        {
            speichert = false;
        }
    }
}
