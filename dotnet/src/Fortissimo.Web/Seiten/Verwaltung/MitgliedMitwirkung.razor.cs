using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Der Reiter "Mitwirkung". Laedt seinen Datensatz selbst, statt ihn von der Seite gereicht
/// zu bekommen: Er aendert das Mitglied an drei Stellen (Formular, Aemter, Material), und
/// nach jeder davon muss er seinen eigenen Stand auffrischen - ein von aussen gereichtes DTO
/// waere danach veraltet, ohne dass die Elternseite es merkt.
public partial class MitgliedMitwirkung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    [Parameter, EditorRequired] public int MitgliedId { get; set; }

    private MitgliedDto? mitglied;
    private IReadOnlyList<ProbenreiheDto> probenreihen = [];
    private IReadOnlyList<StammdatenWertDto> aemter = [];
    private IReadOnlyList<Auswahleintrag> jackengroessen = [];
    private IReadOnlyList<Auswahleintrag> hosengroessen = [];
    private List<AusruestungsgegenstandDto> material = [];
    private List<StammdatenWertDto> ausruestungstypen = [];

    private readonly HashSet<int> gewaehlteProbenreihen = [];
    private bool nimmtAnSpielterminenTeil = true;
    private int? jackengroesseId;
    private int? hosengroesseId;
    private int? neuesAmtId;
    private int? neuesMaterialId;
    private List<AusruestungsgegenstandDto> freiesMaterial = [];

    private bool laeuft = true;
    private bool speichert;
    private bool amtLaeuft;
    private bool materialLaeuft;
    private string? fehler;
    private string? speicherfehler;

    /// Nur die Aemter, die dieses Mitglied noch nicht traegt - dasselbe Vorgehen wie bei den
    /// Instrumentenzuordnungen (`FreieVortragsarten`). Stillgelegte Aemter stehen gar nicht
    /// zur Wahl: Ein neues Amt soll man nur aus den gueltigen vergeben.
    private IReadOnlyList<Auswahleintrag> FreieAemter =>
        [.. aemter
            .Where(a => a.Aktiv && mitglied?.Aemter.All(z => z.AmtId != a.Id) != false)
            .Select(a => new Auswahleintrag(a.Id, a.Wert, a.Sortierung))];

    /// Was gerade an niemanden ausgegeben und nicht ausgemustert ist. Dasselbe Vorgehen wie
    /// bei `FreieAemter`: Zur Wahl steht nur, was sich auch zuordnen laesst.
    private IReadOnlyList<Auswahleintrag> FreiesMaterial =>
        [.. freiesMaterial.Select(s => new Auswahleintrag(s.Id, Materialtext(s)))];

    private string Amtsname(int amtId) => aemter.FirstOrDefault(a => a.Id == amtId)?.Wert ?? $"#{amtId}";

    private string Materialtext(AusruestungsgegenstandDto s)
    {
        var typ = ausruestungstypen.FirstOrDefault(t => t.Id == s.AusruestungstypId)?.Wert ?? "Ausrüstung";
        var kennung = string.IsNullOrWhiteSpace(s.Inventarnummer) ? $"#{s.Id}" : s.Inventarnummer;
        var auspraegung = string.IsNullOrWhiteSpace(s.Auspraegung) ? "" : $", {s.Auspraegung}";
        return $"{typ} ({kennung}{auspraegung})";
    }

    protected override Task OnParametersSetAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            mitglied = await Api.Mitglied(MitgliedId);
            probenreihen = await Api.Probenreihen();
            aemter = await Api.Stammdaten("aemter", auchInaktive: true);
            jackengroessen = Auswahleintrag.Aus(await Api.Stammdaten("jackengroessen", auchInaktive: true),
                mitglied.JackengroesseId, w => w.Id, w => w.Aktiv, w => w.Wert, w => w.Sortierung);
            hosengroessen = Auswahleintrag.Aus(await Api.Stammdaten("hosengroessen", auchInaktive: true),
                mitglied.HosengroesseId, w => w.Id, w => w.Aktiv, w => w.Wert, w => w.Sortierung);
            Vorbelegen(mitglied);
        });

        // Das Material ist eine Randnotiz: Faellt es aus, bleibt der Rest der Seite
        // brauchbar - anders als beim Mitglied selbst, ohne das hier nichts steht.
        if (fehler is null)
        {
            var alle = await Ladehelfer.Notfalls(Api.Ausruestungsgegenstaende());
            material = [.. alle.Where(s => s.AusgegebenAnMitgliedId == MitgliedId && !s.Ausgemustert)];
            freiesMaterial = [.. alle.Where(s => s.AusgegebenAnMitgliedId is null && !s.Ausgemustert)];
            ausruestungstypen = await Ladehelfer.Notfalls(Api.Stammdaten("ausruestungstypen", auchInaktive: true));
        }

        laeuft = false;
    }

    private void Vorbelegen(MitgliedDto m)
    {
        gewaehlteProbenreihen.Clear();
        foreach (var z in m.Probenreihen) gewaehlteProbenreihen.Add(z.ProbenreiheId);
        nimmtAnSpielterminenTeil = m.NimmtAnSpielterminenTeil;
        jackengroesseId = m.JackengroesseId;
        hosengroesseId = m.HosengroesseId;
    }

    private void Umschalten(int probenreiheId)
    {
        if (!gewaehlteProbenreihen.Add(probenreiheId)) gewaehlteProbenreihen.Remove(probenreiheId);
    }

    /// Nur geaenderte Felder gehen hinaus - dieselbe Regel wie im Stammdaten-Formular. Die
    /// Aemter stehen hier NICHT dabei: Sie werden einzeln hinzugefuegt und entfernt und sind
    /// laengst gespeichert, wenn jemand diesen Knopf drueckt.
    private async Task Speichern()
    {
        if (mitglied is not { } alt) return;
        speichert = true;
        speicherfehler = null;
        try
        {
            await Api.MitgliedAendern(MitgliedId, new UpdateMitgliedDto
            {
                ProbenreihenIds = Mengenfeld(gewaehlteProbenreihen, alt.Probenreihen.Select(z => z.ProbenreiheId)),
                NimmtAnSpielterminenTeil = nimmtAnSpielterminenTeil == alt.NimmtAnSpielterminenTeil
                    ? Feld<bool?>.Leer : Feld<bool?>.Mit(nimmtAnSpielterminenTeil),
                JackengroesseId = jackengroesseId == alt.JackengroesseId
                    ? Feld<int?>.Leer : Feld<int?>.Mit(jackengroesseId),
                HosengroesseId = hosengroesseId == alt.HosengroesseId
                    ? Feld<int?>.Leer : Feld<int?>.Mit(hosengroesseId),
            });
            Rueckmeldung.Erfolg("Gespeichert.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            speicherfehler = e.Message;
        }
        finally
        {
            speichert = false;
        }
    }

    /// Nur schicken, wenn sich die Menge wirklich geaendert hat - sonst schriebe jedes
    /// Speichern die Zuordnungen neu, obwohl niemand sie angefasst hat.
    private static Feld<List<int>> Mengenfeld(HashSet<int> jetzt, IEnumerable<int> vorher)
    {
        var alt = vorher.ToHashSet();
        return jetzt.SetEquals(alt) ? Feld<List<int>>.Leer : Feld<List<int>>.Mit([.. jetzt]);
    }

    /// **Die ganze Liste geht hinaus, nicht das eine neue Amt**: `PATCH /mitglieder/{id}`
    /// ersetzt `amtIds` vollstaendig. Der Unterschied faellt nur auf, wenn zwei Leute
    /// gleichzeitig am selben Mitglied arbeiten - dann gewinnt der letzte Stand, wie
    /// ueberall sonst in dieser Anwendung auch.
    private async Task AmtHinzufuegen()
    {
        if (mitglied is not { } m || neuesAmtId is not { } amtId) return;
        amtLaeuft = true;
        try
        {
            await Api.MitgliedAendern(MitgliedId, new UpdateMitgliedDto
            {
                AmtIds = Feld<List<int>>.Mit([.. m.Aemter.Select(z => z.AmtId), amtId]),
            });
            neuesAmtId = null;
            Rueckmeldung.Erfolg("Amt hinzugefügt.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            amtLaeuft = false;
        }
    }

    /// Ohne Rueckfrage: Ein Amt ist schnell wieder vergeben, und der Weg zurueck ist dieselbe
    /// Auswahl darueber. Rueckfragen bleiben dem Loeschen von Datensaetzen vorbehalten.
    private async Task AmtEntfernen(int amtId)
    {
        if (mitglied is not { } m) return;
        amtLaeuft = true;
        try
        {
            await Api.MitgliedAendern(MitgliedId, new UpdateMitgliedDto
            {
                AmtIds = Feld<List<int>>.Mit([.. m.Aemter.Select(z => z.AmtId).Where(id => id != amtId)]),
            });
            Rueckmeldung.Erfolg("Amt entfernt.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            amtLaeuft = false;
        }
    }

    /// Fuehrt auf die Formularseite der Ausruestung - dieselbe, die das Modul selbst nutzt.
    /// Seit dem 2026-09-15 ist das kein Dialog mehr, deshalb ein Sprung statt eines
    /// Fensters. Der Rueckweg fuehrt in die Ausruestungsliste, nicht hierher; wer nur
    /// zuordnen oder zuruecknehmen will, bleibt ohnehin auf dieser Seite.
    private void MaterialBearbeiten(AusruestungsgegenstandDto stueck) =>
        Navigation.NavigateTo($"/ausruestungsgegenstaende/{stueck.Id}/bearbeiten");
    /// Gibt ein Stueck an dieses Mitglied aus. **Das Ausgabedatum wird mitgesetzt** - ohne
    /// es stuende in der Ausruestungsliste "Ausgegeben" ohne Datum, und niemand wuesste seit
    /// wann. Heute in Berliner Zeit, wie ueberall in dieser Anwendung.
    private async Task MaterialZuordnen()
    {
        if (neuesMaterialId is not { } id) return;
        materialLaeuft = true;
        try
        {
            await Api.AusruestungsgegenstandAendern(id, new UpdateAusruestungsgegenstandDto
            {
                AusgegebenAnMitgliedId = Feld<int?>.Mit(MitgliedId),
                Ausgabedatum = Feld<DateTime?>.Mit(Kalendertag.AusEingabe(DateTime.Now)),
            });
            neuesMaterialId = null;
            Rueckmeldung.Erfolg("Material zugeordnet.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            materialLaeuft = false;
        }
    }

    /// Nimmt ein Stueck zurueck in den Bestand. **Das Ausgabedatum wird mit geloescht**: Es
    /// gehoerte zu dieser Ausgabe, nicht zum Gegenstand - stehen zu lassen hiesse, die
    /// naechste Ausgabe traege ein falsches Datum, bis jemand es bemerkt.
    private async Task MaterialZurueckgeben(AusruestungsgegenstandDto stueck)
    {
        materialLaeuft = true;
        try
        {
            await Api.AusruestungsgegenstandAendern(stueck.Id, new UpdateAusruestungsgegenstandDto
            {
                AusgegebenAnMitgliedId = Feld<int?>.Mit(null),
                Ausgabedatum = Feld<DateTime?>.Mit(null),
            });
            Rueckmeldung.Erfolg("Material zurückgenommen.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            materialLaeuft = false;
        }
    }
}
