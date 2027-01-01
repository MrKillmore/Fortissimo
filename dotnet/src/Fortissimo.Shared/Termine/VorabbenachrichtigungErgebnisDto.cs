namespace Fortissimo.Shared.Termine;

/// <summary>
/// Meldet, wie viele Mitglieder die Vorabbenachrichtigung erhalten haben.
/// </summary>
/// <param name="Empfaenger">Die Zahl der Mitglieder, an die die Nachricht ging.</param>
public sealed record VorabbenachrichtigungErgebnisDto(int Empfaenger);
