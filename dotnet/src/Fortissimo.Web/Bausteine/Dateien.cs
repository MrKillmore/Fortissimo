using Microsoft.JSInterop;
using Fortissimo.Shared.Dateien;

namespace Fortissimo.Web.Bausteine;

/// Bietet dem Benutzer eine Datei zum Speichern an. Das Modul (`./dateien.js`) wird erst
/// beim ersten Gebrauch geladen und danach festgehalten.
public sealed class Dateien(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? modul;

    /// Fehlt dem Namen die Endung, wird sie hier aus dem MIME-Typ ergaenzt - an genau
    /// dieser einen Stelle, damit kein Aufrufer sie vergessen kann. Der Anzeigename ist
    /// frei editierbar; wer eine PDF-Datei in "Spielauftrag unterschrieben" umbenennt,
    /// bekaeme sonst eine Datei auf den Rechner, die keinem Programm zuzuordnen ist.
    ///
    /// Dieselbe Regel gilt serverseitig fuer den `Content-Disposition`-Kopf - beide Wege
    /// benutzen denselben Helfer aus `Fortissimo.Shared`, damit sie nicht auseinanderlaufen.
    public async Task Speichere(string dateiname, byte[] inhalt, string mimeTyp)
    {
        modul ??= await js.InvokeAsync<IJSObjectReference>("import", "./dateien.js");
        var name = Dateinamen.ZumHerunterladen(dateiname, mimeTyp);
        await modul.InvokeVoidAsync("speichere", name, Convert.ToBase64String(inhalt), mimeTyp);
    }

    /// Erzeugt eine Objektadresse (`blob:…`) fuer die Vorschau. Der Aufrufer MUSS sie mit
    /// `GibFrei` zurueckgeben - anders als bei `Speichere`, wo ein Zeitgeber im JavaScript
    /// das erledigt. Sonst bleibt der Inhalt bis zum Neuladen der Seite im Browserspeicher;
    /// bei einer Videodatei aus dem Notenarchiv sind das leicht hundert Megabyte.
    public async Task<string> Objektadresse(byte[] inhalt, string mimeTyp)
    {
        modul ??= await js.InvokeAsync<IJSObjectReference>("import", "./dateien.js");
        return await modul.InvokeAsync<string>("objektadresse", Convert.ToBase64String(inhalt), mimeTyp);
    }

    /// Ohne geladenes Modul wurde nie eine Adresse erzeugt - dann still zurueck, statt das
    /// Modul eigens fuers Freigeben zu laden.
    public async Task GibFrei(string adresse)
    {
        if (modul is null) return;
        await modul.InvokeVoidAsync("gibFrei", adresse);
    }

    public async ValueTask DisposeAsync()
    {
        if (modul is not null) await modul.DisposeAsync();
    }
}
