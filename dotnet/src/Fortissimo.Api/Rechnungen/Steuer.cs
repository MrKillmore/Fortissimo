namespace Fortissimo.Api.Rechnungen;

/// <summary>
/// Die Umsatzsteuer wird aus dem Preis herausgerechnet, nicht aufgeschlagen.
///
/// Der mit dem Kunden vereinbarte Terminpreis ist der Endpreis - so wird er verhandelt
/// und so steht er im Spielauftrag. Die Rechnung muss Entgelt und Steuerbetrag trotzdem
/// getrennt ausweisen (§ 14 Abs. 4 UStG), also gilt:
///
///   Steuer = Brutto * Satz / (100 + Satz)
///
/// und nicht Brutto * Satz / 100. Bei 7 % und 500,00 EUR sind das 32,71 EUR, nicht 35,00 EUR.
/// </summary>
public static class Steuer
{
    public static int AusBrutto(int bruttoCent, int steuersatzProzent)
    {
        if (steuersatzProzent <= 0) return 0;
        // Gerundet wird kaufmaennisch (AwayFromZero): ein halber Cent geht auf. .NETs
        // Voreinstellung waere Banker's Rounding (auf gerade) und ergaebe bei exaktem
        // .5-Rest einen anderen Steuerbetrag.
        return (int)Math.Round(bruttoCent * (decimal)steuersatzProzent / (100 + steuersatzProzent), MidpointRounding.AwayFromZero);
    }
}
