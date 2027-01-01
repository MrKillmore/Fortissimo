using System.Text.RegularExpressions;
using Fortissimo.Shared;

namespace Fortissimo.Api.Kundenpost;

/// <summary>
/// Die Platzhalter, die in den pflegbaren Mailtexten für Spielauftrag und Rechnung
/// eingesetzt werden - und die Standardtexte, die gelten, solange nichts gepflegt ist.
///
/// **Warum es hier überhaupt Platzhalter gibt**, obwohl das Ausdrucke-Konzept sie für die
/// Drucktexte ausdrücklich vermieden hat: Bei Einleitung und Schluss eines Dokuments steht
/// der Anlass bereits daneben im Datenteil. Eine E-Mail dagegen besteht fast nur aus dem
/// Anlass - ohne Terminbezeichnung und Datum wäre sie unbrauchbar, und sie wechseln mit
/// jedem Versand.
///
/// Der Satz ist bewusst klein gehalten: sechs Namen, keine Bedingungen, keine Schleifen.
/// Ein Tippfehler im Platzhalter bleibt deshalb sichtbar stehen (siehe <see cref="Setze"/>)
/// statt stillschweigend zu verschwinden.
/// </summary>
public static class Mailtextvorlage
{
    /// Was eingesetzt werden kann, mit einer Erklärung für die Oberfläche. Die Reihenfolge
    /// ist die der Anzeige.
    public static readonly (string Name, string Bedeutung)[] Platzhalter =
    [
        ("anrede", "Sehr geehrte Frau …, / Sehr geehrte Damen und Herren,"),
        ("kunde", "Name des Kunden"),
        ("termin", "Bezeichnung des Termins"),
        ("datum", "Datum des Termins"),
        ("verein", "Name des Vereins"),
        ("rechnungsnummer", "nur bei der Rechnung"),
    ];

    /// <summary>
    /// Ersetzt `{name}` durch den hinterlegten Wert.
    ///
    /// **Ein unbekannter Platzhalter bleibt stehen.** Das ist Absicht: Wer sich vertippt,
    /// sieht `{termine}` im Entwurf und kann es richtigstellen - er sieht den Entwurf ja
    /// vor dem Senden. Würde er still entfernt, ginge eine Mail mit einer Lücke hinaus,
    /// und niemand wüsste warum.
    /// </summary>
    public static string Setze(string vorlage, IReadOnlyDictionary<string, string> werte) =>
        Muster.Replace(vorlage, treffer =>
        {
            var name = treffer.Groups[1].Value.Trim().ToLowerInvariant();
            return werte.TryGetValue(name, out var wert) ? wert : treffer.Value;
        });

    private static readonly Regex Muster = new(@"\{([a-zA-ZäöüÄÖÜß]+)\}", RegexOptions.Compiled);

    // --- Standardtexte -----------------------------------------------------------------
    //
    // Wortgleich zu dem, was bis v3.1.14 fest im KundenpostService stand - nur mit
    // Platzhaltern statt eingesetzter Werte. Sie sind zugleich die Vorbelegung, die die
    // Migration einträgt, und der Rückfall, wenn jemand das Feld leert.

    public static string StandardBetreff(Dokumentart art) => art switch
    {
        Dokumentart.SPIELAUFTRAG => "Spielauftrag: {termin} am {datum}",
        _ => "Rechnung: {termin} am {datum}",
    };

    public static string StandardText(Dokumentart art) => art switch
    {
        Dokumentart.SPIELAUFTRAG => string.Join('\n',
            "{anrede}", "",
            "anbei erhalten Sie den Spielauftrag für {termin} am {datum}.", "",
            "Bitte senden Sie uns den unterschriebenen Auftrag zurück.", "",
            "Mit freundlichen Grüßen", "{verein}"),
        _ => string.Join('\n',
            "{anrede}", "",
            "anbei erhalten Sie die Rechnung für {termin} am {datum}.", "",
            "Vielen Dank für Ihren Auftrag.", "",
            "Mit freundlichen Grüßen", "{verein}"),
    };
}
