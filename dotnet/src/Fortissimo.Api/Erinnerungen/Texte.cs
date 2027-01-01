using Fortissimo.Api.Common;

namespace Fortissimo.Api.Erinnerungen;

/// Ein offener Termin, wie er in der Zusage-Erinnerung aufgelistet wird.
public sealed record OffenerTermin(string Uuid, string Bezeichnung, DateTime Datum, DateTime AntwortBis);

/// Ein bereits zugesagter, bevorstehender Termin, wie er in der Termin-Erinnerung
/// beschrieben wird.
public sealed record BevorstehenderTermin(
    string Bezeichnung,
    DateTime Datum,
    string? Treffpunkt,
    string? TreffpunktUhrzeit,
    string? Auftrittsort,
    string? AuftrittsortUhrzeit);

public sealed record Mailtext(string Betreff, string Text);

/// Die Texte der automatischen Erinnerungen - getrennt vom Versand, damit sich die
/// Formulierung ohne Datenbank und SMTP pruefen laesst.
public static class Texte
{
    /// Datum/AntwortBis stehen als UTC-Mitternacht in der Datenbank (sie kommen aus einem
    /// `&lt;input type="date"&gt;`) und werden deshalb unveraendert formatiert, ohne
    /// Zeitzonenumrechnung.
    private static string Datum(DateTime d) => Datumsformat.Tagesdatum(d);

    /// `appBasisUrl` kommt bereits ohne abschliessenden Schraegstrich - Konfiguration.AppBasisUrl
    /// stellt das einmalig fuer alle Aufrufer sicher, statt dass jede Verwendungsstelle trimmt.
    public static Mailtext ZusageErinnerungText(string mitgliedName, IReadOnlyList<OffenerTermin> offene, string appBasisUrl)
    {
        var zeilen = offene.SelectMany(t => new[]
        {
            $"• {t.Bezeichnung} — {Datum(t.Datum)}, Rückmeldung bis {Datum(t.AntwortBis)}",
            $"  {appBasisUrl}/zusage/{t.Uuid}",
            "",
        });

        // Der Name gehoert in den Betreff: Ein Elternteil, das selbst Mitglied ist, bekommt
        // zwei dieser Mails - ohne Namen waeren beide im Posteingang nicht zu unterscheiden.
        var betreff = offene.Count == 1
            ? $"{mitgliedName}: Rückmeldung fehlt zu einem Termin"
            : $"{mitgliedName}: Rückmeldung fehlt zu {offene.Count} Terminen";

        // Namensanrede statt "du": Bei einem Kind geht dieselbe Mail an die
        // Erziehungsberechtigten, "von dir fehlt noch" waere dort falsch adressiert.
        var text = string.Join('\n', new[]
            {
                $"Für {mitgliedName} fehlt noch eine Rückmeldung zu folgenden Terminen:",
                "",
            }
            .Concat(zeilen)
            .Concat(
            [
                "Über den jeweiligen Link lässt sich direkt zu- oder absagen — eine Anmeldung",
                "ist dafür nicht nötig.",
            ]));

        return new Mailtext(betreff, text);
    }

    /// <summary>
    /// Erzeugt die Geburtstagsmail an die Verwaltung.
    /// </summary>
    /// <remarks>
    /// Der Link führt direkt in den Mitgliedsdatensatz, wo Telefonnummer und Anschrift stehen -
    /// der übliche nächste Schritt ist ein Anruf oder eine Karte.
    /// </remarks>
    /// <param name="kinder">Die aufzuführenden Geburtstagskinder; nie leer.</param>
    /// <param name="heute">Der Berliner Kalendertag als UTC-Mitternacht.</param>
    /// <param name="vereinsname">Der Vereinsname, als Unterschrift.</param>
    /// <param name="appBasisUrl">Die Basisadresse der Anwendung ohne abschließenden Schrägstrich.</param>
    /// <returns>Betreff und Text der Mail.</returns>
    public static Mailtext GeburtstagText(IReadOnlyList<Geburtstagskind> kinder, DateTime heute, string vereinsname, string appBasisUrl)
    {
        var betreff = kinder.Count == 1
            ? $"Geburtstag heute: {kinder[0].Name} ({kinder[0].Alter})"
            : $"{kinder.Count} Geburtstage heute";

        var zeilen = kinder.SelectMany(k => new[]
        {
            k.Alter > 0 ? $"• {k.Name} — wird {k.Alter}" : $"• {k.Name}",
            $"  {appBasisUrl}/mitglieder/{k.MitgliedId}/bearbeiten",
            "",
        });

        var text = string.Join('\n', new[]
            {
                kinder.Count == 1 ? $"Heute, am {Datum(heute)}, hat Geburtstag:" : $"Heute, am {Datum(heute)}, haben Geburtstag:",
                "",
            }
            .Concat(zeilen)
            .Concat([vereinsname]));

        return new Mailtext(betreff, text);
    }

    /// Ohne persoenliche Anrede: Diese Erinnerung geht als **eine** Nachricht an alle
    /// Zusager eines Termins - je Mitglied eine eigene waere bei dreissig Zusagern dreissig
    /// Eintraege in der Nachrichtenuebersicht fuer denselben Termin. Bei der
    /// Zusage-Erinnerung ist das anders: dort hat jeder eine andere Terminliste.
    public static Mailtext TerminErinnerungText(BevorstehenderTermin termin)
    {
        var angaben = Terminangaben(termin);

        var text = string.Join('\n', new[]
            {
                "Erinnerung an einen zugesagten Termin:",
                "",
                $"{termin.Bezeichnung}, {Datum(termin.Datum)}",
            }
            .Concat(angaben)
            .Concat(
            [
                "",
                "Der Termin ist im Anhang als Kalendereintrag beigefügt.",
            ]));

        return new Mailtext($"Erinnerung: {termin.Bezeichnung} am {Datum(termin.Datum)}", text);
    }

    /// <summary>
    /// Erzeugt die Vorabbenachrichtigung an alle Mitglieder mit einer Zusage an einem Termin.
    /// </summary>
    /// <remarks>
    /// Ohne persönliche Anrede und ohne Antwortlink: Es ist eine reine Information, an die
    /// sich keine Aktion anschließt. Wie bei <see cref="TerminErinnerungText"/> geht sie als
    /// <b>eine</b> Nachricht an alle. Einen Kalenderanhang gibt es bewusst nicht, weil sich
    /// Zeit oder Treffpunkt noch ändern können und sonst doppelte Kalendereinträge entstünden.
    /// </remarks>
    /// <param name="termin">Der Termin, auf den sich die Nachricht bezieht.</param>
    /// <param name="vortext">Ein freier Text vor den Termindetails, oder <see langword="null"/>.</param>
    /// <returns>Betreff und Text der Nachricht.</returns>
    public static Mailtext VorabbenachrichtigungText(BevorstehenderTermin termin, string? vortext)
    {
        List<string> zeilen = [];
        if (!string.IsNullOrWhiteSpace(vortext))
        {
            zeilen.Add(vortext.Trim());
            zeilen.Add("");
        }

        zeilen.Add("Vorabinformation zu einem Termin:");
        zeilen.Add("");
        zeilen.Add($"{termin.Bezeichnung}, {Datum(termin.Datum)}");
        zeilen.AddRange(Terminangaben(termin));

        return new Mailtext($"Vorabinformation: {termin.Bezeichnung} am {Datum(termin.Datum)}", string.Join('\n', zeilen));
    }

    /// <summary>
    /// Stellt die Zeilen zu Treffpunkt und Auftritt zusammen, soweit sie am Termin gepflegt sind.
    /// </summary>
    /// <param name="termin">Der Termin.</param>
    /// <returns>Die Zeilen; leer, wenn weder Treffpunkt noch Auftrittsort gesetzt sind.</returns>
    private static List<string> Terminangaben(BevorstehenderTermin termin)
    {
        var angaben = new List<string>();
        if (termin.Treffpunkt is not null)
            angaben.Add($"Treffpunkt: {termin.Treffpunkt}{(termin.TreffpunktUhrzeit is not null ? $", {termin.TreffpunktUhrzeit} Uhr" : "")}");
        if (termin.Auftrittsort is not null)
            angaben.Add($"Auftritt: {termin.Auftrittsort}{(termin.AuftrittsortUhrzeit is not null ? $", {termin.AuftrittsortUhrzeit} Uhr" : "")}");
        return angaben;
    }
}
