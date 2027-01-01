using Fortissimo.Api.Common;
using Fortissimo.Api.Kundenpost;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Pdf;
using Fortissimo.Shared;
using Fortissimo.Shared.Vereinsdaten;
using Microsoft.Extensions.Logging;

namespace Fortissimo.Api.Vereinsdaten;

/// Briefkopf und Textbausteine des Vereins. Solange nichts gepflegt ist, arbeitet alles
/// weiter: Die Oberflaeche weist ueber /vereinsdaten/pflichtangaben auf fehlende Angaben hin,
/// ein harter Fehler waere schlimmer als eine unvollstaendige Rechnung, die man sieht und
/// nachbessert.
public sealed class VereinsdatenService(
    VereinsdatenRepository repository,
    Konfiguration konfig,
    DateianhaengeService dateianhaenge,
    ILogger<VereinsdatenService> logger)
{
    public async Task<VereinsdatenDto> Lade() => Zu(await repository.Finde() ?? await repository.Erstelle(konfig.Vereinsname));

    public async Task<VereinsdatenDto> Speichere(UpdateVereinsdatenDto dto)
    {
        await Lade(); // stellt sicher, dass der Datensatz existiert.
        return Zu(await repository.Aktualisiere(dto));
    }

    /// Was fuer eine ordnungsgemaesse Rechnung noch fehlt - leere Liste heisst vollstaendig.
    public async Task<PflichtangabenAntwort> PflichtangabenPruefen()
    {
        var daten = await Lade();
        var fehlt = new List<string>();
        if (string.IsNullOrWhiteSpace(daten.Strasse) || string.IsNullOrWhiteSpace(daten.Ort)) fehlt.Add("Anschrift des Vereins");
        if (string.IsNullOrWhiteSpace(daten.Steuernummer) && string.IsNullOrWhiteSpace(daten.UstIdNr))
            fehlt.Add("Steuernummer oder Umsatzsteuer-Identifikationsnummer");
        if (string.IsNullOrWhiteSpace(daten.Iban)) fehlt.Add("Bankverbindung");
        return new PflichtangabenAntwort(fehlt);
    }

    /// Fuer jede Dokumentart einen Eintrag zurueckgeben, auch wenn noch keiner gespeichert
    /// ist - sonst muesste die Maske zwei Faelle unterscheiden.
    public async Task<List<DruckvorlageDto>> LadeVorlagen()
    {
        var vorhandene = await repository.AlleDruckvorlagen();
        return Enum.GetValues<Dokumentart>()
            .Select(art => vorhandene.SingleOrDefault(v => v.Dokumentart == art) is { } v
                ? new DruckvorlageDto(v.Id, v.Dokumentart, v.Einleitung, v.Schluss, v.MailBetreff, v.MailText)
                : new DruckvorlageDto(0, art, null, null,
                    // Noch nichts gepflegt: Die Oberfläche zeigt den Standardtext, statt
                    // ein leeres Feld - so sieht der Benutzer, was tatsächlich verschickt
                    // würde, und kann daran weiterschreiben.
                    Mailtextvorlage.StandardBetreff(art), Mailtextvorlage.StandardText(art)))
            .ToList();
    }

    public async Task<DruckvorlageDto> SpeichereVorlage(Dokumentart dokumentart, UpdateDruckvorlageDto dto)
    {
        var v = await repository.SpeichereVorlage(dokumentart, dto);
        return new DruckvorlageDto(v.Id, v.Dokumentart, v.Einleitung, v.Schluss, v.MailBetreff, v.MailText);
    }

    /// Die Texte einer Dokumentart, wie der PDF-Erzeuger sie erwartet.
    public async Task<Drucktexte> TexteFuer(Dokumentart dokumentart)
    {
        var vorlage = await repository.FindeVorlage(dokumentart);
        return new Drucktexte(vorlage?.Einleitung, vorlage?.Schluss);
    }

    /// <summary>
    /// Der Briefkopf fuer den PDF-Erzeuger, mit dem Logo als Daten-URI.
    /// </summary>
    public async Task<VereinsdatenFuerDruck> FuerDruck()
    {
        var daten = await Lade();
        return new VereinsdatenFuerDruck(
            daten.Name, daten.Strasse, daten.Plz, daten.Ort, daten.Telefon, daten.Email, daten.Webseite,
            daten.Steuernummer, daten.UstIdNr, daten.Kleinunternehmer, daten.BankName, daten.Iban, daten.Bic,
            daten.VertretenDurch, daten.Druckfusszeile, await LogoAlsDatenUri(daten.LogoDateianhangId));
    }

    /// Das Logo kommt aus der eigenen Ablage und wird eingebettet - der Erzeuger darf
    /// bewusst keine fremden Adressen abrufen. Ein fehlendes oder nicht ladbares Logo darf
    /// keine Rechnung verhindern, deshalb nur eine Warnung statt eines Fehlers.
    private async Task<string?> LogoAlsDatenUri(int? dateianhangId)
    {
        if (dateianhangId is null) return null;

        try
        {
            var anhang = await dateianhaenge.FindById(dateianhangId.Value);
            if (!anhang.MimeType.StartsWith("image/", StringComparison.Ordinal)) return null;

            using var ziel = new MemoryStream();
            await dateianhaenge.Herunterladen(anhang.StorageKey, ziel);
            return $"data:{anhang.MimeType};base64,{Convert.ToBase64String(ziel.ToArray())}";
        }
        catch (Exception fehler)
        {
            logger.LogWarning("Logo {DateianhangId} konnte nicht geladen werden: {Fehler}", dateianhangId, fehler.Message);
            return null;
        }
    }

    private static VereinsdatenDto Zu(Fortissimo.Data.Entitaeten.Vereinsdaten v) => new(
        v.Id, v.Name, v.Strasse, v.Plz, v.Ort, v.Telefon, v.Email, v.Webseite, v.Steuernummer, v.UstIdNr,
        v.Kleinunternehmer, v.UmsatzsteuerProzent, v.BankName, v.Iban, v.Bic, v.VertretenDurch, v.Druckfusszeile, v.LogoDateianhangId, v.AktualisiertAm);
}
