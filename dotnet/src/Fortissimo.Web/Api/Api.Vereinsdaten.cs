using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Vereinsdaten;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Vereinsdaten - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Legt serverseitig an, wenn noch nichts da ist (VereinsdatenService.Lade) - dieser
    /// Endpunkt antwortet also nie mit 404.
    public Task<VereinsdatenDto> Vereinsdaten() => Hole<VereinsdatenDto>("vereinsdaten");

    /// NUR fuer Administratoren (Rollenangabe an der Controller-Methode, nicht an der
    /// Klasse). Eine Verwaltungskraft bekommt hier eine 403 - deshalb blendet die Maske
    /// den Speichern-Knopf fuer sie aus, statt sie ins Leere laufen zu lassen.
    public Task<VereinsdatenDto> VereinsdatenAendern(UpdateVereinsdatenDto dto) =>
        Aendere<VereinsdatenDto>("vereinsdaten", dto);

    /// Welche Pflichtangaben einer ordnungsgemaessen Rechnung fehlen - in deutschem
    /// Klartext, drei moegliche Saetze (VereinsdatenService.PflichtangabenPruefen):
    /// "Anschrift des Vereins", "Steuernummer oder Umsatzsteuer-Identifikationsnummer",
    /// "Bankverbindung".
    public Task<PflichtangabenAntwort> Pflichtangaben() =>
        Hole<PflichtangabenAntwort>("vereinsdaten/pflichtangaben");

    /// Liefert IMMER zwei Eintraege, einen je Dokumentart. Eine noch nie gespeicherte
    /// Vorlage kommt mit `Id = 0` und leeren Texten - die Id ist hier KEIN Existenznachweis.
    public Task<List<DruckvorlageDto>> Druckvorlagen() =>
        Hole<List<DruckvorlageDto>>("vereinsdaten/druckvorlagen");

    /// Der Pfad traegt den ENUM-NAMEN, nicht eine Id: `vereinsdaten/druckvorlagen/RECHNUNG`.
    /// NUR fuer Administratoren.
    public Task<DruckvorlageDto> DruckvorlageAendern(Dokumentart art, UpdateDruckvorlageDto dto) =>
        Aendere<DruckvorlageDto>($"vereinsdaten/druckvorlagen/{art}", dto);

    /// Die einzige Stelle, an der aus der Vorgangsart ein Pfadstueck wird.
    private static string Pfad(Kundenpostart art) =>
        art == Kundenpostart.Rechnung ? "rechnungen" : "spielauftraege";
}
