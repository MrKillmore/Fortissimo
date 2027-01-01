namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Beschreibt eine Einstellung, die ein zeitgesteuerter Lauf über sich selbst anbietet.
/// </summary>
/// <param name="Schluessel">Die stabile Kennung innerhalb des Laufs; sie leitet sich nie aus Anzeigetexten ab.</param>
/// <param name="Bezeichnung">Der Anzeigename.</param>
/// <param name="Beschreibung">Ein Satz dazu, was die Einstellung bewirkt.</param>
/// <param name="Art">Ob die Einstellung eine Zahl oder ein Schalter ist.</param>
/// <param name="Einheit">Die Einheit einer Zahl, zum Beispiel „Tage“, oder <see langword="null"/>.</param>
/// <param name="Vorgabe">Der Wert, der gilt, solange niemand etwas einstellt; bei einem Schalter 0 oder 1.</param>
/// <param name="Minimum">Der kleinste erlaubte Wert; bei einem Schalter 0.</param>
/// <param name="Maximum">Der größte erlaubte Wert; bei einem Schalter 1.</param>
/// <param name="MussGroesserSeinAls">Die Kennung einer anderen Option desselben Laufs, deren Wert dieser übertreffen muss, oder <see langword="null"/>.</param>
public sealed record LaufOption(
    string Schluessel, string Bezeichnung, string Beschreibung, LaufOptionArt Art, string? Einheit,
    int Vorgabe, int Minimum, int Maximum, string? MussGroesserSeinAls = null);
