using System.Text.Json;
using Microsoft.JSInterop;

namespace Fortissimo.Web.Bausteine;

/// Wie der Benutzer eine Liste verlassen hat: Suchtext, Seite, Zeilen je Seite, Sortierung
/// und die Vorauswahl der Seite.
///
/// **Warum es das gibt** (Nutzer am 2026-09-19): "Wenn man in Tabellen arbeitet und dann in
/// das Einzelformular geht, muss überall die Möglichkeit sein, wieder zur Liste
/// zurückzuspringen, und zwar genau mit der Selektion/Einstellung, wie man sie verlassen
/// hat - auch beim Paging." Wer auf Seite 3 der Mitgliederliste einen Satz anfasst, will
/// danach wieder auf Seite 3 stehen, nicht am Anfang.
///
/// **sessionStorage wie beim [IReihenfolgespeicher], nicht localStorage**: Der Stand gehört
/// zu diesem Tab und dieser Sitzung. Ein zweiter Tab hat womöglich einen anderen Filter
/// offen, und morgen früh will niemand die Suche von gestern vorfinden. Die
/// Spaltenauswahl liegt aus demselben Grund umgekehrt im localStorage - sie ist eine
/// Einrichtung, kein Arbeitsstand.
public sealed record Listenstand(
    string Suche = "",
    int Seite = 0,
    int ProSeite = 25,
    string? Sortierspalte = null,
    bool Absteigend = false,
    string? Vorauswahl = null)
{
    public static readonly Listenstand Leer = new();

    /// Ob sich der Stand vom Ausgangszustand unterscheidet. Ein unveränderter Stand wird
    /// nicht geschrieben: Sonst legte jeder Listenaufruf einen Eintrag an, auch wenn
    /// niemand etwas eingestellt hat.
    public bool Bemerkenswert => this != Leer;
}

public interface IListenstandspeicher
{
    Task<Listenstand> Lade(string speicherId);
    Task Speichere(string speicherId, Listenstand stand);
}

public sealed class Listenstandspeicher(IJSRuntime js) : IListenstandspeicher
{
    private static string Schluessel(string speicherId) => $"fortissimo.listenstand.{speicherId}";

    public async Task<Listenstand> Lade(string speicherId)
    {
        try
        {
            var roh = await js.InvokeAsync<string?>("sessionStorage.getItem", Schluessel(speicherId));
            if (string.IsNullOrEmpty(roh)) return Listenstand.Leer;
            return JsonSerializer.Deserialize<Listenstand>(roh) ?? Listenstand.Leer;
        }
        catch (Exception)
        {
            // Ein gesperrter Speicher oder ein Rest aus einer früheren Fassung darf die
            // Liste nicht umreissen - dann steht sie eben am Anfang.
            return Listenstand.Leer;
        }
    }

    public async Task Speichere(string speicherId, Listenstand stand)
    {
        try
        {
            if (!stand.Bemerkenswert)
            {
                await js.InvokeVoidAsync("sessionStorage.removeItem", Schluessel(speicherId));
                return;
            }

            await js.InvokeVoidAsync("sessionStorage.setItem", Schluessel(speicherId),
                JsonSerializer.Serialize(stand));
        }
        catch (Exception)
        {
            // bewusst still - siehe Reihenfolgespeicher
        }
    }
}
