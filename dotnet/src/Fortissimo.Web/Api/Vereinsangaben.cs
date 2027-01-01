using Fortissimo.Shared.Version;

namespace Fortissimo.Web.Api;

/// Versionsnummer und Vereinsname, einmal geholt und gemerkt.
///
/// Beide stehen in derselben Antwort (`GET /version`, ohne Anmeldung erreichbar) und
/// aendern sich nur mit einem neuen Abbild. Ohne diesen Zwischenspeicher fragten die
/// Kopfleiste und der Fuss der Seitenleiste **gleichzeitig dasselbe** ab - sie stehen
/// nebeneinander auf jeder Verwaltungsseite.
///
/// `laufend` haelt den Abruf fest, nicht nur sein Ergebnis: Sonst starteten zwei
/// Komponenten, die im selben Renderdurchlauf fragen, zwei Anfragen, ehe die erste
/// zurueck ist.
public sealed class Vereinsangaben(Api api)
{
    private Task<VersionsInfo?>? laufend;

    public Task<VersionsInfo?> Hole() => laufend ??= Lade();

    private async Task<VersionsInfo?> Lade()
    {
        // Bleibt die Antwort aus, bleibt der Platz leer - eine Fehlermeldung in der
        // Kopfleiste waere fuer einen Nebenwert unangemessen (wie in `Sidebarfuss`).
        // Der fehlgeschlagene Versuch wird NICHT gemerkt: Beim naechsten Zugriff darf es
        // erneut versucht werden, sonst bliebe der Name bis zum Neuladen der Seite weg.
        VersionsInfo? info = null;
        var fehler = await Ladehelfer.Fehlermeldung(async () => info = await api.Version());
        if (fehler is not null) laufend = null;
        return info;
    }
}
