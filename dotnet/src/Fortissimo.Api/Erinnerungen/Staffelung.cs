using Fortissimo.Api.Common;

namespace Fortissimo.Api.Erinnerungen;

/// Die Staffelung der Zusage-Erinnerungen.
///
/// Reine Funktionen auf bereits berechneten Zeitpunkten (Frist-Ende, letzte Erinnerung,
/// jetzt) - keine Zeitzonen-Umrechnung noetig, weil hier nur echte verstrichene Zeit
/// zwischen zwei Zeitpunkten gezaehlt wird, kein Kalendertag bestimmt wird (das leistet
/// bereits <see cref="Common.Antwortfrist"/> fuer das Frist-Ende, das hier hereinkommt).
public static class Staffelung
{
    private static readonly TimeSpan Tag = TimeSpan.FromDays(1);

    /// Der Abstand zwischen zwei Erinnerungen, gestaffelt nach der verbleibenden Zeit bis
    /// zur Antwortfrist.
    ///
    /// Gerechnet wird in **Tagen, nicht in Kalendermonaten**: "drei Monate" waeren je
    /// nach Startdatum zwischen 89 und 92 Tage lang, und ein Grenzfall, der mal so und mal
    /// anders ausgeht, ist bei einer Automatik nicht nachvollziehbar.
    public static int ErinnerungsabstandTage(DateTime fristEnde, DateTime jetzt, Staffelungswerte werte)
    {
        // Math.Floor (nicht Truncate/Cast auf int): bei negativer Differenz muss zum
        // naechstkleineren Wert gerundet werden, wie JavaScripts Math.floor - eine
        // schlichte int-Umwandlung wuerde stattdessen Richtung Null runden.
        var restTage = (int)Math.Floor((fristEnde - jetzt) / Tag);

        if (restTage > werte.GrenzeOben) return werte.AbstandWeit;
        if (restTage > werte.GrenzeUnten) return werte.AbstandMittel;
        return werte.AbstandNah;
    }

    /// Ist fuer diese Zusage heute wieder eine Erinnerung faellig?
    ///
    /// Nach Ablauf der Frist wird nicht mehr gemahnt - dann ist die Gelegenheit vorbei und
    /// eine weitere Mail nur noch aergerlich. Wurde noch nie gemahnt, ist sofort faellig:
    /// die erste Mail ist die Einladung.
    public static bool ErinnerungFaellig(DateTime fristEnde, DateTime? letzteErinnerung, DateTime jetzt, Staffelungswerte werte)
    {
        if (jetzt > fristEnde) return false;
        if (letzteErinnerung is not { } letzte) return true;

        // Nach Kalendertagen in Berlin, nicht nach 24-Stunden-Spannen: Die Datenbank vermerkt den Versand erst
        // Sekunden nach Laufbeginn, und bei Abstand 1 fiele sonst jeder zweite Tag aus.
        var vergangeneTage = (Zeitzone.NachBerlin(jetzt).Date - Zeitzone.NachBerlin(letzte).Date).Days;
        return vergangeneTage >= ErinnerungsabstandTage(fristEnde, jetzt, werte);
    }
}
