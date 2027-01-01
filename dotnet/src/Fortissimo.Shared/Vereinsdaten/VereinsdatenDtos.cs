using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Vereinsdaten;

public sealed record VereinsdatenDto(
    int Id, string Name, string? Strasse, string? Plz, string? Ort, string? Telefon, string? Email,
    string? Webseite, string? Steuernummer, string? UstIdNr, bool Kleinunternehmer, int UmsatzsteuerProzent,
    string? BankName, string? Iban, string? Bic, string? VertretenDurch,
    /// Frei formulierte Zeilen unter den Pflichtangaben im Fuss von Spielauftrag und
    /// Rechnung. Mehrzeilig - jede Zeile wird zu einer Fusszeile.
    string? Druckfusszeile,
    int? LogoDateianhangId, DateTime AktualisiertAm);

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis. `Name` (Pflichttext) und `UmsatzsteuerProzent`
/// (bestimmt den Satz kuenftiger Rechnungen) lehnen ein explizites `null` ab - siehe
/// FeldPflicht&lt;T&gt; in Musikstuecke fuer dasselbe Muster bei VortragsartId.
/// `Kleinunternehmer` bleibt dagegen wie Musikstuecke.Repertoire: ein explizites `null` wird
/// fuer dieses Bool-Flag stillschweigend ignoriert statt abgelehnt, da "loeschen" fuer ein
/// Flag keine eigene Bedeutung hat. Alle uebrigen Felder sind echte Nullable-Spalten und
/// bleiben ueber `Feld&lt;T&gt;.Mit(null)` loeschbar.
public sealed class UpdateVereinsdatenDto
{
    private Feld<string> _name;

    [FeldMindestlaenge(1, ErrorMessage = "Name darf nicht leer sein")]
    [FeldPflicht<string>(ErrorMessage = "Name darf nicht auf null gesetzt werden")]
    public Feld<string> Name
    {
        get => _name;
        set => _name = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    public Feld<string> Strasse { get; set; }
    public Feld<string> Plz { get; set; }
    public Feld<string> Ort { get; set; }
    public Feld<string> Telefon { get; set; }
    public Feld<string> Email { get; set; }
    public Feld<string> Webseite { get; set; }
    public Feld<string> Steuernummer { get; set; }
    public Feld<string> UstIdNr { get; set; }
    public Feld<bool?> Kleinunternehmer { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Umsatzsteuersatz darf nicht auf null gesetzt werden")]
    [FeldBereich(0, 25, ErrorMessage = "Umsatzsteuersatz muss zwischen 0 und 25 liegen")]
    public Feld<int?> UmsatzsteuerProzent { get; set; }

    public Feld<string> BankName { get; set; }
    public Feld<string> Iban { get; set; }
    public Feld<string> Bic { get; set; }
    public Feld<string> VertretenDurch { get; set; }

    /// Die Laengengrenze ist keine technische: Der Fuss eines Briefes ist ein schmaler
    /// Streifen, und was dort nicht mehr hineinpasst, schiebt den Brieftext nach oben. 500
    /// Zeichen sind rund acht Zeilen in 7,5 pt - mehr als jede Pflichtangabe braucht.
    [FeldHoechstlaenge(500, ErrorMessage = "Fußzeile darf höchstens 500 Zeichen lang sein")]
    public Feld<string> Druckfusszeile { get; set; }
    public Feld<int?> LogoDateianhangId { get; set; }
}

public sealed record PflichtangabenAntwort(List<string> Fehlend);

public sealed record DruckvorlageDto(int Id, Dokumentart Dokumentart, string? Einleitung, string? Schluss,
    /// Betreff und Text der E-Mail, mit der das Dokument an den Kunden geht. Anders als
    /// Einleitung/Schluss dürfen sie Platzhalter enthalten - siehe `Mailtextvorlage`.
    string? MailBetreff, string? MailText);

/// Folgt dem projektweiten Feld&lt;T&gt;-Muster: ein weggelassenes Feld bleibt unangetastet,
/// nur ein ausdrueckliches `null` loescht es.
public sealed class UpdateDruckvorlageDto
{
    public Feld<string> Einleitung { get; set; }
    public Feld<string> Schluss { get; set; }
    public Feld<string> MailBetreff { get; set; }
    public Feld<string> MailText { get; set; }
}
