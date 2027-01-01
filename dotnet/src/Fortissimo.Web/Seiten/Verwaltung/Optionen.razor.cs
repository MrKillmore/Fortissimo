using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Vereinsdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>Represents the options page: settings, club data, texts and files.</summary>
public partial class Optionen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private AuthenticationStateProvider Zustand { get; set; } = null!;

    private VereinsdatenDto? daten;
    private List<DruckvorlageDto> vorlagen = [];
    private List<string> fehlend = [];
    private bool laeuft = true;
    private bool speichert;
    private string? fehler;

    /// Ein Fehler NACH dem ersten erfolgreichen Laden - er steht neben dem Formular, nicht
    /// an seiner Stelle. `Ladezustand` rendert seinen Fehlerzweig STATT des Inhalts; ein
    /// `fehler` an dieser Stelle loeschte das ausgefuellte Formular samt der Eingaben, die
    /// der Benutzer noch nicht gespeichert hat. Gegenstueck zu `taktfehler` in
    /// NachrichtDetail und `nachladefehler` in Einzelproben.
    private string? nachladefehler;

    /// Beginnt als false, wie in VerwaltungNavigation.razor.cs: Die
    /// Speichern-Knoepfe blenden dadurch fuer den Wimpernschlag bis zur Aufloesung kurz AUS
    /// statt kurz EIN - die sichere Richtung. Ein Rollengate ist das nicht; das haelt der
    /// Endpunkt (403).
    private bool istAdmin;

    // -- Der Formularzustand des Briefkopfs. Jedes Feld wird gegen den GELADENEN Stand
    //    verglichen, damit nur Geaendertes ins PATCH geht.
    private string name = "";
    private string strasse = "";
    private string plz = "";
    private string ort = "";
    private string telefon = "";
    private string email = "";
    private string webseite = "";
    private string steuernummer = "";
    private string ustIdNr = "";
    private string bankName = "";
    private string iban = "";
    private string bic = "";
    private string vertretenDurch = "";
    private string druckfusszeile = "";
    private int umsatzsteuer;
    private bool kleinunternehmer;

    /// Der Formularzustand der zwei Druckvorlagen, je Dokumentart. Ein Woerterbuch statt
    /// zweier Felderpaare: Die Zahl der Dokumentarten steht im Enum, nicht in dieser Seite.
    private readonly Dictionary<Dokumentart, (string Einleitung, string Schluss, string MailBetreff, string MailText)> texte = [];

    private static string VorlagenTitel(Dokumentart art) =>
        art == Dokumentart.SPIELAUFTRAG ? "Spielauftrag" : "Rechnung";

    /// Die vier Hinweistexte unter den Vorlagenfeldern.
    private static string Hinweis(Dokumentart art, bool einleitung) => (art, einleitung) switch
    {
        (Dokumentart.SPIELAUFTRAG, true) =>
            "Steht über den Termindaten, z. B. „hiermit bestätigen wir Ihnen folgenden Auftritt:“",
        (Dokumentart.SPIELAUFTRAG, false) =>
            "Steht über dem Unterschriftsfeld — hier gehören eure Bedingungen hin: Absagefristen, "
            + "Verpflegung, Stromanschluss.",
        (Dokumentart.RECHNUNG, true) =>
            "Steht über der Betragstabelle, z. B. „für unseren Auftritt berechnen wir Ihnen:“",
        _ => "Steht unter der Betragstabelle — Zahlungsfrist, Dank, Hinweise.",
    };

    private string Einleitung(Dokumentart art) => texte.TryGetValue(art, out var t) ? t.Einleitung : "";

    private string Schluss(Dokumentart art) => texte.TryGetValue(art, out var t) ? t.Schluss : "";

    private string MailBetreff(Dokumentart art) => texte.TryGetValue(art, out var t) ? t.MailBetreff : "";

    private string MailText(Dokumentart art) => texte.TryGetValue(art, out var t) ? t.MailText : "";

    private void EinleitungGeaendert(Dokumentart art, string wert) =>
        texte[art] = (wert, Schluss(art), MailBetreff(art), MailText(art));

    private void SchlussGeaendert(Dokumentart art, string wert) =>
        texte[art] = (Einleitung(art), wert, MailBetreff(art), MailText(art));

    private void MailBetreffGeaendert(Dokumentart art, string wert) =>
        texte[art] = (Einleitung(art), Schluss(art), wert, MailText(art));

    private void MailTextGeaendert(Dokumentart art, string wert) =>
        texte[art] = (Einleitung(art), Schluss(art), MailBetreff(art), wert);

    /// Die einsetzbaren Platzhalter, wie sie unter den Feldern stehen. Die Rechnungsnummer
    /// gibt es nur bei der Rechnung - beim Spielauftrag bliebe sie leer und stiftete nur
    /// Verwirrung.
    private static IEnumerable<string> Platzhalterhilfe(Dokumentart art) =>
        Mailplatzhalter.Fuer(art).Select(p => $"{{{p.Name}}} = {p.Bedeutung}");

    protected override async Task OnInitializedAsync()
    {
        var benutzer = (await Zustand.GetAuthenticationStateAsync()).User;
        istAdmin = benutzer.IsInRole(nameof(Role.ADMINISTRATOR));
        await Laden();
    }

    /// Alle drei Abrufe im Hauptblock, keiner unter `Notfalls`: Das ist ein FORMULAR.
    /// Faellt `Vereinsdaten()` aus, gaebe es nichts zu
    /// bearbeiten; faellt `Druckvorlagen()` aus, staenden zwei leere Textfelder da, und ein
    /// Speichern darauf LEERTE die gespeicherten Texte. Faellt `Pflichtangaben()` aus,
    /// behauptete die gruene Marke "Rechnungsangaben vollständig", obwohl niemand nachgesehen
    /// hat - die gefaehrlichste der drei, weil sie beruhigt.
    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            daten = await Api.Vereinsdaten();
            vorlagen = await Api.Druckvorlagen();
            fehlend = (await Api.Pflichtangaben()).Fehlend;
            JahreVorbelegen(await Api.Optionen());
            Vorbelegen(daten);
            druckfusszeile = daten.Druckfusszeile ?? "";
            texte.Clear();
            foreach (var v in vorlagen)
                texte[v.Dokumentart] = (v.Einleitung ?? "", v.Schluss ?? "", v.MailBetreff ?? "", v.MailText ?? "");
        });
        laeuft = false;
    }

    private void Vorbelegen(VereinsdatenDto d)
    {
        name = d.Name;
        strasse = d.Strasse ?? "";
        plz = d.Plz ?? "";
        ort = d.Ort ?? "";
        telefon = d.Telefon ?? "";
        email = d.Email ?? "";
        webseite = d.Webseite ?? "";
        steuernummer = d.Steuernummer ?? "";
        ustIdNr = d.UstIdNr ?? "";
        bankName = d.BankName ?? "";
        iban = d.Iban ?? "";
        bic = d.Bic ?? "";
        vertretenDurch = d.VertretenDurch ?? "";
        umsatzsteuer = d.UmsatzsteuerProzent;
        kleinunternehmer = d.Kleinunternehmer;
    }

    /// Zurueckgeschickt wird nie die Leseform: `UpdateVereinsdatenDto` kennt weder `Id`
    /// noch `AktualisiertAm`, der Typ ist hier die Whitelist.
    ///
    /// `LogoDateianhangId` wird NICHT gesetzt: Es gibt dafuer keine Bedienflaeche, und ein
    /// ungefragt mitgeschickter Wert waere eine Aenderung, die niemand angefordert hat.
    /// Als benannte Luecke gefuehrt.
    ///
    /// `Kleinunternehmer` und `UmsatzsteuerProzent` werden nur bei Aenderung gesetzt und nie
    /// auf null: Letzteres traegt `[FeldPflicht]` und ergaebe eine 400.
    private async Task<bool> BriefkopfSpeichern()
    {
        // Nicht nur ausgeblendet, sondern verriegelt: Ohne Speichern-Knopf bleibt das
        // EditForm ueber die Eingabetaste absendbar (implizites Absenden), und eine
        // Verwaltungskraft liefe in die 403 des Servers statt in den Satz "Diese Angaben
        // aendert der Administrator". Die eigentliche Regel haelt weiterhin der Server.
        if (!istAdmin || daten is not { } d) return false;
        // KEIN StateHasChanged hier, anders als an der Nachrichtenseite: Der Zwischenzustand
        // ("Wird gespeichert…", gesperrter Knopf) erscheint auch ohne. Den Absendevorgang
        // behandelt das EditForm, und das rendert bei seinem eigenen Rendervorgang sein
        // ChildContent mit, in dem `speichert` steht.
        speichert = true;
        try
        {
            var dto = new UpdateVereinsdatenDto
            {
                Name = FeldEingabe.Geaendert(name, d.Name),
                Strasse = FeldEingabe.Geaendert(strasse, d.Strasse),
                Plz = FeldEingabe.Geaendert(plz, d.Plz),
                Ort = FeldEingabe.Geaendert(ort, d.Ort),
                Telefon = FeldEingabe.Geaendert(telefon, d.Telefon),
                Email = FeldEingabe.Geaendert(email, d.Email),
                Webseite = FeldEingabe.Geaendert(webseite, d.Webseite),
                Steuernummer = FeldEingabe.Geaendert(steuernummer, d.Steuernummer),
                UstIdNr = FeldEingabe.Geaendert(ustIdNr, d.UstIdNr),
                BankName = FeldEingabe.Geaendert(bankName, d.BankName),
                Iban = FeldEingabe.Geaendert(iban, d.Iban),
                Bic = FeldEingabe.Geaendert(bic, d.Bic),
                VertretenDurch = FeldEingabe.Geaendert(vertretenDurch, d.VertretenDurch),
                UmsatzsteuerProzent = umsatzsteuer == d.UmsatzsteuerProzent
                    ? Feld<int?>.Leer
                    : Feld<int?>.Mit(umsatzsteuer),
                Kleinunternehmer = kleinunternehmer == d.Kleinunternehmer
                    ? Feld<bool?>.Leer
                    : Feld<bool?>.Mit(kleinunternehmer),
            };
            daten = await Api.VereinsdatenAendern(dto);
            Vorbelegen(daten);
            Rueckmeldung.Erfolg("Vereinsdaten gespeichert.");
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
            return false;
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Vereinsdaten konnten nicht gespeichert werden.");
            return false;
        }
        finally
        {
            speichert = false;
        }

        // Erst NACH dem gelungenen Speichern und ausserhalb seines try: Die Pflichtangaben
        // haengen an genau diesen Feldern und gehoeren neu gefragt, statt die Marke stehen
        // zu lassen - aber ein Ausfall DIESER Abfrage ist kein
        // fehlgeschlagenes Speichern. Im gemeinsamen try stuende nach einem gelungenen
        // PATCH die Meldung "Die Vereinsdaten konnten nicht gespeichert werden." auf dem
        // Schirm, und der Benutzer schriebe seine Aenderung ein zweites Mal.
        await PflichtangabenNachladen();
        return true;
    }

    /// Eigene Meldung, und der zuletzt bekannte Stand bleibt stehen: Eine geleerte Liste
    /// hiesse "Rechnungsangaben vollständig", obwohl niemand nachgesehen hat.
    private async Task PflichtangabenNachladen() =>
        nachladefehler = await Ladehelfer.Fehlermeldung(
            async () => fehlend = (await Api.Pflichtangaben()).Fehlend,
            "Die Pflichtangaben konnten nicht neu geprüft werden.");

    /// Gespeichert wird ueber die DOKUMENTART im Pfad, nie ueber die Id: Eine noch nie
    /// gespeicherte Vorlage kommt mit `Id = 0` (VereinsdatenService.LadeVorlagen liefert
    /// immer zwei Eintraege, auch ungespeicherte).
    private async Task VorlageSpeichern(Dokumentart art)
    {
        // BEWUSST UNGEPRUEFTE TIEFENVERTEIDIGUNG: Anders als der Riegel in
        // `BriefkopfSpeichern` ist dieser ueber das DOM nicht erreichbar - der Reiter
        // "Texte" hat kein <form>, und der Knopf wird fuer Nicht-Administratoren gar nicht
        // erst gerendert. Die Zeile steht trotzdem, weil ein spaeterer Umbau des Reiters
        // auf ein Formular sie brauchen wuerde; sie ist aber durch keinen Test gedeckt.
        // Die eigentliche Regel haelt der Server.
        if (!istAdmin) return;
        if (vorlagen.FirstOrDefault(v => v.Dokumentart == art) is not { } alt) return;
        speichert = true;
        try
        {
            var dto = new UpdateDruckvorlageDto
            {
                Einleitung = FeldEingabe.Geaendert(Einleitung(art), alt.Einleitung),
                Schluss = FeldEingabe.Geaendert(Schluss(art), alt.Schluss),
                MailBetreff = FeldEingabe.Geaendert(MailBetreff(art), alt.MailBetreff),
                MailText = FeldEingabe.Geaendert(MailText(art), alt.MailText),
            };
            var neu = await Api.DruckvorlageAendern(art, dto);
            vorlagen = [.. vorlagen.Select(v => v.Dokumentart == art ? neu : v)];
            texte[art] = (neu.Einleitung ?? "", neu.Schluss ?? "", neu.MailBetreff ?? "", neu.MailText ?? "");
            Rueckmeldung.Erfolg($"Vorlage „{VorlagenTitel(art)}“ gespeichert.");
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Vorlage konnte nicht gespeichert werden.");
        }
        finally
        {
            speichert = false;
        }
    }
}
