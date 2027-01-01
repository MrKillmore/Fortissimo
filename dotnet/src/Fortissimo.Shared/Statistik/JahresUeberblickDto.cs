namespace Fortissimo.Shared.Statistik;

/// <summary>Represents the key figures of one calendar year.</summary>
/// <param name="Jahr">The calendar year.</param>
/// <param name="Termine">The number of appointments that took place.</param>
/// <param name="EinnahmenCent">The income in cents.</param>
/// <param name="Zusagequote">The share of accepted invitations.</param>
/// <param name="NichtErschienen">The share of acceptances without attendance.</param>
/// <param name="Eintritte">The number of members who joined.</param>
/// <param name="Austritte">The number of members who left.</param>
public sealed record JahresUeberblickDto(
    int Jahr, int Termine, int EinnahmenCent, QuoteEintrag Zusagequote, QuoteEintrag NichtErschienen,
    int Eintritte, int Austritte);
