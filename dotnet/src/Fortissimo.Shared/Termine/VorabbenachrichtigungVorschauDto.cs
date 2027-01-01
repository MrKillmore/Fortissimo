namespace Fortissimo.Shared.Termine;

/// <summary>
/// Zeigt vor dem Versand, was die Vorabbenachrichtigung enthält und wen sie erreicht.
/// </summary>
/// <param name="Empfaenger">Die Zahl der Mitglieder mit einer Zusage an diesem Termin.</param>
/// <param name="Betreff">Der Betreff der Nachricht.</param>
/// <param name="Text">Der vollständige Text der Nachricht.</param>
public sealed record VorabbenachrichtigungVorschauDto(int Empfaenger, string Betreff, string Text);
