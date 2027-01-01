using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Stammblaetter;
using Fortissimo.Shared.Users;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Stammdaten-Machart - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Die Kategorien der einfachen Stammdaten - sie stehen in der Datenbank, nicht im Code.
    public Task<List<StammdatenKategorieDto>> StammdatenKategorien() =>
        Hole<List<StammdatenKategorieDto>>("stammdaten");

    /// Die Werte einer Stammdaten-Kategorie. `auchInaktive` schaltet auf `?alle=1` - die
    /// Pflegeseiten brauchen auch die abgeschalteten Werte (sonst verschwaende ein einmal
    /// deaktivierter Wert aus der Liste und liesse sich nie wieder einschalten), ein
    /// Formular nur die aktiven. EscapeDataString, weil der Schluessel Teil des Pfads ist.
    public Task<List<StammdatenWertDto>> Stammdaten(string kategorieKey, bool auchInaktive = false) =>
        Hole<List<StammdatenWertDto>>($"stammdaten/{Uri.EscapeDataString(kategorieKey)}{(auchInaktive ? "?alle=1" : "")}");

    public Task<StammdatenWertDto> StammdatenWertAnlegen(string kategorieKey, CreateWertDto dto) =>
        Poste<StammdatenWertDto>($"stammdaten/{Uri.EscapeDataString(kategorieKey)}", dto);

    /// Der Aenderungspfad geht ueber die Id des Werts, nicht ueber die Kategorie:
    /// PATCH stammdaten/werte/{id} (siehe StammdatenController).
    public Task<StammdatenWertDto> StammdatenWertAendern(int id, UpdateWertDto dto) =>
        Aendere<StammdatenWertDto>($"stammdaten/werte/{id}", dto);

    public Task<List<InstrumententypDto>> Instrumententypen() =>
        Hole<List<InstrumententypDto>>("instrumententypen");

    public Task<InstrumententypDto> InstrumententypAnlegen(CreateInstrumententypDto dto) =>
        Poste<InstrumententypDto>("instrumententypen", dto);

    public Task<InstrumententypDto> InstrumententypAendern(int id, UpdateInstrumententypDto dto) =>
        Aendere<InstrumententypDto>($"instrumententypen/{id}", dto);

    public Task<List<ProbenreiheDto>> Probenreihen() => Hole<List<ProbenreiheDto>>("probenreihen");

    public Task<ProbenreiheDto> ProbenreiheAnlegen(CreateProbenreiheDto dto) =>
        Poste<ProbenreiheDto>("probenreihen", dto);

    public Task<ProbenreiheDto> ProbenreiheAendern(int id, UpdateProbenreiheDto dto) =>
        Aendere<ProbenreiheDto>($"probenreihen/{id}", dto);

    public Task<List<TerminartDto>> Terminarten() => Hole<List<TerminartDto>>("terminarten");

    public Task<TerminartDto> TerminartAnlegen(CreateTerminartDto dto) =>
        Poste<TerminartDto>("terminarten", dto);

    public Task<TerminartDto> TerminartAendern(int id, UpdateTerminartDto dto) =>
        Aendere<TerminartDto>($"terminarten/{id}", dto);

    /// Die vollstaendige Mitgliederliste. Gebraucht ueberall dort, wo ein Formular ein
    /// Mitglied auswaehlen laesst (Ausruestung, Benutzer).
    public Task<List<MitgliedDto>> Mitglieder() => Hole<List<MitgliedDto>>("mitglieder");

    public Task<MitgliedDto> Mitglied(int id) => Hole<MitgliedDto>($"mitglieder/{id}");

    public Task<MitgliedDto> MitgliedAnlegen(CreateMitgliedDto dto) => Poste<MitgliedDto>("mitglieder", dto);

    public Task<MitgliedDto> MitgliedAendern(int id, UpdateMitgliedDto dto) =>
        Aendere<MitgliedDto>($"mitglieder/{id}", dto);

    public Task<List<AusruestungsgegenstandDto>> Ausruestungsgegenstaende() =>
        Hole<List<AusruestungsgegenstandDto>>("ausruestungsgegenstaende");

    public Task<AusruestungsgegenstandDto> AusruestungsgegenstandAnlegen(CreateAusruestungsgegenstandDto dto) =>
        Poste<AusruestungsgegenstandDto>("ausruestungsgegenstaende", dto);

    public Task<AusruestungsgegenstandDto> AusruestungsgegenstandAendern(int id, UpdateAusruestungsgegenstandDto dto) =>
        Aendere<AusruestungsgegenstandDto>($"ausruestungsgegenstaende/{id}", dto);

    public Task<List<BenutzerDto>> Benutzer() => Hole<List<BenutzerDto>>("users");

    public Task<BenutzerDto> BenutzerAnlegen(CreateUserDto dto) => Poste<BenutzerDto>("users", dto);

    public Task<BenutzerDto> BenutzerAendern(int id, UpdateUserDto dto) =>
        Aendere<BenutzerDto>($"users/{id}", dto);

    /// Setzt ein neues Passwort von aussen (Administrator). Der Server setzt dabei
    /// MussPasswortAendern - die Person muss es beim naechsten Anmelden selbst wechseln.
    /// Die Antwort ist der Benutzer, wird hier aber nicht gebraucht: Die Seite laedt danach
    /// ohnehin neu.
    /// <summary>
    /// Stammblätter als PDF. POST, nicht GET: Eine Auswahl von 105 Mitgliedern gehört
    /// nicht in eine Adresszeile - dieselbe Überlegung wie beim Listendruck.
    /// </summary>
    public async Task<byte[]> Stammblaetter(Bausteine.Stammblattart art, List<int> ids)
    {
        var pfad = art == Bausteine.Stammblattart.Mitglieder ? "stammblaetter/mitglieder" : "stammblaetter/kunden";
        using var antwort = await client.PostAsJsonAsync(pfad, new StammblattAnfrageDto { Ids = ids }, Fortissimo.Shared.Json.JsonVertrag.Optionen);
        await Pruefe(antwort);
        return await antwort.Content.ReadAsByteArrayAsync();
    }

    /// Das Konto verschwindet, das Mitglied bleibt - es verliert nur seinen Zugang.
    public Task BenutzerLoeschen(int id) => Entferne($"users/{id}");

    public Task BenutzerPasswortSetzen(int id, string passwort, bool einladungSenden = false) =>
        Poste($"users/{id}/passwort", new SetPasswordDto { Passwort = passwort, EinladungSenden = einladungSenden });
}
