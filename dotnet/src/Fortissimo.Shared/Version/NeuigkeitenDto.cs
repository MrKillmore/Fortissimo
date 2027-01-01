namespace Fortissimo.Shared.Version;

/// <summary>
/// Die Antwort auf die Frage, ob der angemeldete Benutzer nach einer Änderung der Anwendung auf „Was ist neu“ hingewiesen werden soll.
/// </summary>
/// <param name="Zeigen"><see langword="true"/>, wenn es seit dem letzten Besuch des Benutzers Neuigkeiten gibt, die er noch nicht gesehen hat.</param>
public record NeuigkeitenDto(bool Zeigen);
