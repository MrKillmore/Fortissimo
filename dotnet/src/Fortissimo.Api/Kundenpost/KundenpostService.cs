using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Mail;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Kundenpost;
using Microsoft.EntityFrameworkCore;
// Namensalias noetig: "Mail" ist hier sowohl der Namensraum (Fortissimo.Api.Mail) als
// auch der darin liegende Typ - unqualifiziert waere das mehrdeutig (CS0118).
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Kundenpost;

/// Post an Kunden: Spielauftrag und Rechnung als PDF im Anhang.
///
/// Bewusst **nicht** ueber die Nachrichten-Zustellschicht (BenachrichtigungService):
/// deren Empfaenger sind Mitglieder, Kunden passen dort nicht hinein. Ausserdem
/// muesste ein PDF sonst base64-kodiert in der Datenbank liegen. Der Versand geht
/// deshalb direkt ueber den Mailer, das PDF wird beim Senden aus der Ablage geholt,
/// und der Stand steht am Vorgang.
///
/// Der Versand laeuft **synchron**: Es ist genau ein Empfaenger, jemand steht davor
/// und will wissen, ob es geklappt hat - anders als beim Rundschreiben an alle.
public sealed class KundenpostService(FortissimoDbContext db, IMailVersand mail, DateianhaengeService dateianhaenge, Konfiguration konfig)
{
    private static string KundenAdresse(Kunde kunde)
    {
        var email = kunde.Email?.Trim();
        if (string.IsNullOrEmpty(email))
            throw HttpFehler.Ungueltig($"Beim Kunden \"{kunde.Name}\" ist keine E-Mail-Adresse hinterlegt");
        return email;
    }

    private static string Anrede(string? ansprechpartner) =>
        ansprechpartner is not null ? $"Guten Tag {ansprechpartner}," : "Sehr geehrte Damen und Herren,";

    private static string Datum(DateTime d) => Datumsformat.Tagesdatum(d);

    private async Task<Spielauftrag> LadeSpielauftrag(int id)
    {
        var spielauftrag = await db.Spielauftraege.Include(s => s.Termin).ThenInclude(t => t.Kunde)
            .SingleOrDefaultAsync(s => s.Id == id);
        if (spielauftrag is null) throw HttpFehler.NichtGefunden($"Spielauftrag {id} existiert nicht");
        if (spielauftrag.Termin.Kunde is null) throw HttpFehler.Ungueltig("Dem Termin ist kein Kunde zugeordnet");
        return spielauftrag;
    }

    private async Task<Rechnung> LadeRechnung(int id)
    {
        var rechnung = await db.Rechnungen.Include(r => r.Termin).ThenInclude(t => t.Kunde)
            .SingleOrDefaultAsync(r => r.Id == id);
        if (rechnung is null) throw HttpFehler.NichtGefunden($"Rechnung {id} existiert nicht");
        if (rechnung.Termin.Kunde is null) throw HttpFehler.Ungueltig("Dem Termin ist kein Kunde zugeordnet");
        return rechnung;
    }

    public async Task<MailentwurfDto> EntwurfSpielauftrag(int id)
    {
        var spielauftrag = await LadeSpielauftrag(id);
        return await Entwurf(Dokumentart.SPIELAUFTRAG, spielauftrag.Termin, null);
    }

    public async Task<MailentwurfDto> EntwurfRechnung(int id)
    {
        var rechnung = await LadeRechnung(id);
        return await Entwurf(Dokumentart.RECHNUNG, rechnung.Termin, rechnung.Rechnungsnummer);
    }

    /// <summary>
    /// Baut den Mailentwurf aus der gepflegten Vorlage (Vereinsdaten → „Texte auf den
    /// Ausdrucken") und setzt die Platzhalter ein.
    ///
    /// **Rückfall auf den Standardtext, wenn nichts gepflegt ist.** Eine leere Mail an
    /// einen Kunden wäre schlimmer als eine unveränderte - und das Feld kann leer sein:
    /// Der Benutzer darf es löschen, und für eine Installation, die vor v3.1.15 aufgesetzt
    /// wurde, hat die Migration zwar vorbelegt, aber verlassen sollte sich darauf niemand.
    /// </summary>
    private async Task<MailentwurfDto> Entwurf(Dokumentart art, Termin termin, string? rechnungsnummer)
    {
        var kunde = termin.Kunde!;
        var vorlage = await db.Druckvorlagen.AsNoTracking().SingleOrDefaultAsync(v => v.Dokumentart == art);

        var werte = new Dictionary<string, string>
        {
            ["anrede"] = Anrede(kunde.Ansprechpartner),
            ["kunde"] = kunde.Name,
            ["termin"] = termin.Bezeichnung,
            ["datum"] = Datum(termin.Datum),
            ["verein"] = konfig.Vereinsname,
            // Beim Spielauftrag gibt es keine - der Platzhalter bliebe dann sichtbar
            // stehen, was richtig ist: Er gehört dort nicht hinein.
            ["rechnungsnummer"] = rechnungsnummer ?? "",
        };

        var betreff = Leer(vorlage?.MailBetreff) ? Mailtextvorlage.StandardBetreff(art) : vorlage!.MailBetreff!;
        var text = Leer(vorlage?.MailText) ? Mailtextvorlage.StandardText(art) : vorlage!.MailText!;

        return new MailentwurfDto(
            KundenAdresse(kunde),
            Mailtextvorlage.Setze(betreff, werte),
            Mailtextvorlage.Setze(text, werte));
    }

    private static bool Leer(string? wert) => string.IsNullOrWhiteSpace(wert);

    /// Holt das PDF eines Vorgangs aus der Dateiablage.
    ///
    /// Der Vorgang merkt sich seine Datei selbst; eine Suche ueber entityType/entityId
    /// waere mehrdeutig, seit alle Unterlagen eines Kunden am selben Schluessel haengen.
    private async Task<MailAnhang> LadePdf(int? dateianhangId)
    {
        if (dateianhangId is null)
            throw HttpFehler.NichtGefunden("Zu diesem Vorgang ist kein PDF abgelegt - bitte den Vorgang neu erzeugen");

        var anhang = await dateianhaenge.FindById(dateianhangId.Value);
        using var inhalt = new MemoryStream();
        await dateianhaenge.Herunterladen(anhang.StorageKey, inhalt);
        return new MailAnhang(anhang.Dateiname, inhalt.ToArray(), anhang.MimeType);
    }

    public async Task SendeSpielauftrag(int id, SendeKundenpostDto inhalt)
    {
        var spielauftrag = await LadeSpielauftrag(id);
        var an = KundenAdresse(spielauftrag.Termin.Kunde!);
        var anhang = await LadePdf(spielauftrag.DateianhangId);

        // Erst senden, dann vermerken: Scheitert der Versand, steht am Vorgang nichts,
        // was das Gegenteil behauptet.
        await mail.Sende(new MailNachricht(an, inhalt.Betreff, inhalt.Text, Anhang: anhang));

        spielauftrag.VersendetAm = DateTime.UtcNow;
        spielauftrag.VersendetAn = an;
        // Ein bereits unterschriebener Auftrag faellt nicht auf "versendet" zurueck.
        if (spielauftrag.Status == SpielauftragStatus.ERSTELLT) spielauftrag.Status = SpielauftragStatus.VERSENDET;
        await db.SaveChangesAsync();
    }

    public async Task SendeRechnung(int id, SendeKundenpostDto inhalt)
    {
        var rechnung = await LadeRechnung(id);
        var an = KundenAdresse(rechnung.Termin.Kunde!);
        var anhang = await LadePdf(rechnung.DateianhangId);

        await mail.Sende(new MailNachricht(an, inhalt.Betreff, inhalt.Text, Anhang: anhang));

        // Kein Statuswechsel: Der Rechnungsstatus sagt, ob bezahlt wurde - nicht, ob
        // verschickt wurde. Das steht im Versandvermerk.
        rechnung.VersendetAm = DateTime.UtcNow;
        rechnung.VersendetAn = an;
        await db.SaveChangesAsync();
    }
}
