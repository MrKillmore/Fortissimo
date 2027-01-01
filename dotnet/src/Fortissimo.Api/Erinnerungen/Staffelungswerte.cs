namespace Fortissimo.Api.Erinnerungen;

/// <summary>
/// Hält die Einstellungen der Staffelung: wie oft je Stufe erinnert wird und wo die Stufen beginnen.
/// </summary>
/// <param name="AbstandWeit">Der Abstand in Tagen bei mehr als <paramref name="GrenzeOben"/> Tagen bis zur Frist.</param>
/// <param name="AbstandMittel">Der Abstand in Tagen bei mehr als <paramref name="GrenzeUnten"/> bis höchstens <paramref name="GrenzeOben"/> Tagen.</param>
/// <param name="AbstandNah">Der Abstand in Tagen bei höchstens <paramref name="GrenzeUnten"/> Tagen bis zur Frist.</param>
/// <param name="GrenzeOben">Die Tage bis zur Frist, über denen der weite Abstand gilt.</param>
/// <param name="GrenzeUnten">Die Tage bis zur Frist, über denen der mittlere Abstand gilt.</param>
public readonly record struct Staffelungswerte(int AbstandWeit, int AbstandMittel, int AbstandNah, int GrenzeOben, int GrenzeUnten)
{
    /// <summary>Gets die Werte, die gelten, solange die Verwaltung nichts einstellt: 7, 3 und 1 Tag bei den Grenzen 90 und 30 Tage.</summary>
    public static Staffelungswerte Vorgabe { get; } = new(7, 3, 1, 90, 30);

    /// <summary>Liest die Werte aus den wirksamen Einstellungen des Erinnerungslaufs.</summary>
    /// <param name="werte">Der wirksame Wert je Kennung der Einstellung.</param>
    /// <returns>Die Werte der Staffelung.</returns>
    public static Staffelungswerte Aus(IReadOnlyDictionary<string, int> werte) => new(
        werte[ErinnerungenLauf.OptionAbstandWeit],
        werte[ErinnerungenLauf.OptionAbstandMittel],
        werte[ErinnerungenLauf.OptionAbstandNah],
        werte[ErinnerungenLauf.OptionGrenzeOben],
        werte[ErinnerungenLauf.OptionGrenzeUnten]);
}
