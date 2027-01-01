namespace Fortissimo.Shared.Erinnerungen;

/// Ergebnis eines Zusage-Erinnerungslaufs (siehe ErinnerungenService.ZusageErinnerungen).
public sealed record ZusageErinnerungErgebnisDto(int Mitglieder, int Zusagen);

/// Ergebnis eines Termin-Erinnerungslaufs (siehe ErinnerungenService.TerminErinnerungen).
public sealed record TerminErinnerungErgebnisDto(int Termine, int Empfaenger);

/// Antwort von POST erinnerungen/jetzt (entspricht der TS-Rueckgabe { zusagen, termine }).
public sealed record ErinnerungenLaufDto(ZusageErinnerungErgebnisDto Zusagen, TerminErinnerungErgebnisDto Termine);

/// Antwort von POST erinnerungen/termin/:id (entspricht der TS-Rueckgabe { zusagen }).
public sealed record ErinnerungenFuerTerminDto(ZusageErinnerungErgebnisDto Zusagen);
