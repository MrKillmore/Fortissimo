using Fortissimo.Shared;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Empfaengerfilter
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter, EditorRequired] public IReadOnlyList<MitgliedDto> Mitglieder { get; set; } = [];

    /// Bekommt die gefundenen Ids; die Maske ergaenzt sie zur bisherigen Auswahl.
    [Parameter, EditorRequired] public EventCallback<IReadOnlyList<int>> Ergaenzt { get; set; }

    private List<StammdatenWertDto> register = [];
    private List<ProbenreiheDto> probenreihen = [];
    private List<TerminMitVorgaengenDto> termine = [];
    private bool laedtTermin;
    private string? ladefehler;

    private IReadOnlyList<Auswahleintrag> Register =>
        [.. register.Select(r => new Auswahleintrag(r.Id, r.Wert, r.Sortierung))];

    /// Nur AKTIVE Probenreihen: Eine stillgelegte Reihe hat keine Empfaenger mehr, die man
    /// anschreiben wollte.
    private IReadOnlyList<Auswahleintrag> Probenreihen =>
        [.. probenreihen.Where(p => p.Aktiv).Select(p => new Auswahleintrag(p.Id, p.Wert))];

    private IReadOnlyList<Auswahleintrag> Termine =>
        [.. termine.Select(t => new Auswahleintrag(t.Id, $"{t.Bezeichnung} · {Anzeige.Tagesdatum(t.Datum)}"))];

    protected override async Task OnInitializedAsync()
    {
        // Einer nach dem anderen, mit EINER gemeinsamen Meldung: Die drei Listen speisen
        // drei Auswahlfelder, und ein stumm leeres Feld ist schlechter als ein Satz.
        ladefehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            register = await Api.Stammdaten("register-stimmlagen");
            probenreihen = await Api.Probenreihen();
            termine = await Api.Termine();
        });
        // Die Servermeldung wird ANGEHAENGT, nicht ersetzt: `Ladehelfer.Fehlermeldung` reicht
        // bei einem `ApiFehler` die Fachmeldung des Servers durch; der Zusatz sagt nur, was
        // trotzdem noch geht.
        if (ladefehler is not null)
            ladefehler += " Die Schnellfilter stehen deshalb nicht zur Verfügung; Empfänger lassen sich weiterhin einzeln auswählen.";
    }

    // `DateTime.UtcNow` statt eines eingespritzten Zeitgebers: Die Grenze, die `IstAktiv`
    // zieht, ist ein Kalendertag - und genau den pruefen die Tests von `Mitgliederfilter`
    // schon mit einem festen `heute`.
    private Task AlleAktiven() => Ergaenzt.InvokeAsync(Mitgliederfilter.Aktive(Mitglieder, DateTime.UtcNow));

    private Task RegisterGewaehlt(int? id) => id is { } r
        ? Ergaenzt.InvokeAsync(Mitgliederfilter.NachRegister(Mitglieder, r, DateTime.UtcNow))
        : Task.CompletedTask;

    private Task ProbenreiheGewaehlt(int? id) => id is { } p
        ? Ergaenzt.InvokeAsync(Mitgliederfilter.NachProbenreihe(Mitglieder, p, DateTime.UtcNow))
        : Task.CompletedTask;

    /// Der einzige Filter mit einem eigenen Serveraufruf: Wer fuer einen Termin zugesagt
    /// hat, weiss nur die Zusagenliste dieses Termins.
    private async Task TerminGewaehlt(int? id)
    {
        if (id is not { } terminId) return;
        laedtTermin = true;
        try
        {
            var zusagen = await Api.TerminZusagen(terminId);
            await Ergaenzt.InvokeAsync(
                [.. zusagen.Where(z => z.Status == ZusageStatus.ZUGESAGT).Select(z => z.MitgliedId)]);
        }
        catch (ApiFehler e)
        {
            ladefehler = e.Message;
        }
        catch (Exception)
        {
            ladefehler = "Die Zusagen zu diesem Termin konnten nicht geladen werden.";
        }
        finally
        {
            laedtTermin = false;
        }
    }
}
