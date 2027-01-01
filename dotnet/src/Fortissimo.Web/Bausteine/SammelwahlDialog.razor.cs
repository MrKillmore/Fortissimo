using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Siehe SammelwahlDialog.razor. Die Fehlerbehandlung ist dieselbe wie im
/// <see cref="RueckfrageDialog"/> - dort steht die ausfuehrliche Begruendung, warum auch
/// die breite `Exception` gefangen wird.
public partial class SammelwahlDialog
{
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Der volle Satz ueber der Auswahl - "Für 12 markierte Dateien eine neue Kategorie
    /// setzen:".
    [Parameter, EditorRequired] public string Frage { get; set; } = null!;

    /// Die Aufschrift des Auswahlfelds ("Kategorie").
    [Parameter, EditorRequired] public string Beschriftung { get; set; } = null!;

    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Eintraege { get; set; } = [];

    /// Was mit dem gewaehlten Wert geschieht. Wirft die Aktion einen ApiFehler, bleibt der
    /// Dialog offen und zeigt die Servermeldung - die Auswahl geht dabei nicht verloren.
    [Parameter, EditorRequired] public Func<int, Task> Tun { get; set; } = null!;

    /// Die Erfolgsmeldung, fertig formuliert ("12 Dateien umsortiert."). Die Zahl darin darf
    /// die der markierten Zeilen sein: Die Sammelvorgaenge arbeiten nach alles-oder-nichts,
    /// ein Teilerfolg, ueber den die Meldung luege, kann gar nicht entstehen.
    [Parameter, EditorRequired] public string ErfolgsMeldung { get; set; } = null!;

    [Parameter] public string KnopfText { get; set; } = "Übernehmen";

    /// Vorbelegung des Felds. Ohne sie bleibt der Knopf gesperrt, bis etwas gewaehlt ist -
    /// das ist hier der Normalfall: Eine Vorbelegung waere geraten, und ein Fehlgriff traefe
    /// gleich alle markierten Zeilen.
    [Parameter] public int? Vorbelegung { get; set; }

    private int? gewaehlt;
    private string? fehler;

    protected override void OnInitialized() => gewaehlt = Vorbelegung;

    private async Task<bool> Ausfuehren()
    {
        // Ohne Wert geschieht nichts - der Knopf ist dann ohnehin gesperrt
        // (`Pflichtfelder`), aber ein Submit per Eingabetaste kaeme daran vorbei.
        if (gewaehlt is not { } wert) return false;

        fehler = null;
        try
        {
            await Tun(wert);
            Rueckmeldung.Erfolg(ErfolgsMeldung);
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
        catch (Exception)
        {
            fehler = "Das hat nicht geklappt. Bitte später noch einmal versuchen.";
            return false;
        }
    }
}
