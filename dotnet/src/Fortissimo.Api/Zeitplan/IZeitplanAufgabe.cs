using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Definiert einen zeitgesteuerten Lauf (Ersatz für @Cron), der sich selbst beschreibt und deshalb
/// ohne Änderung am Frontend in der Jobliste der Verwaltung erscheint.
/// </summary>
/// <remarks>
/// Alles, was die Registrierung vor dem Start braucht, ist statisch: <c>AddZeitplanAufgabe</c>
/// liest und prüft es (<c>T.StandardTakt</c>), ohne eine Instanz zu erzeugen - die ließe sich zu
/// diesem Zeitpunkt nur über den vollen DI-Container bilden, dessen Registrierung noch läuft.
/// Ohne diese Prüfung fiele ein ungültiger Standard erst beim ersten Lauf auf; die Ausnahme
/// entkäme aus <c>Task.WhenAll</c> in <c>ExecuteAsync</c> und stoppte unter dem Standardverhalten
/// von <c>BackgroundService</c> den ganzen Host statt nur den betroffenen Lauf.
///
/// Wer einen neuen Lauf anlegt, setzt dieses Interface um und registriert ihn mit
/// <c>AddZeitplanAufgabe&lt;T&gt;()</c>. Die Zeiten gelten in Europe/Berlin.
/// </remarks>
public interface IZeitplanAufgabe
{
    /// <summary>Gets die stabile Kennung des Laufs; sie steht in Log, Protokoll und Datenbank und leitet sich nie aus Anzeigetexten ab.</summary>
    static abstract string Schluessel { get; }

    /// <summary>Gets den Anzeigenamen des Laufs.</summary>
    static abstract string Bezeichnung { get; }

    /// <summary>Gets einen Satz dazu, was der Lauf tut.</summary>
    static abstract string Beschreibung { get; }

    /// <summary>Gets a value indicating whether der Lauf ohne Einstellung der Verwaltung läuft.</summary>
    static abstract bool StandardAktiv { get; }

    /// <summary>Gets den Takt, der gilt, solange die Verwaltung nichts anderes einstellt.</summary>
    static abstract Takt StandardTakt { get; }

    /// <summary>Gets die Einstellungen, die der Lauf der Verwaltung anbietet; leer, wenn er keine hat.</summary>
    static virtual IReadOnlyList<LaufOption> Optionen => [];

    /// <summary>Führt den Lauf einmal aus.</summary>
    /// <param name="ct">Ein Token zum Abbrechen des Laufs.</param>
    /// <returns>Eine Aufgabe, die den Lauf darstellt; ihr Ergebnis nennt Erfolg und Meldung.</returns>
    Task<LaufErgebnis> Ausfuehren(CancellationToken ct);
}
