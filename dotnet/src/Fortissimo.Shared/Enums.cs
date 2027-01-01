namespace Fortissimo.Shared;

// Member heissen wie die Postgres-Labels, weil Npgsql sie unveraendert abbildet
// (NpgsqlNullNameTranslator) und die API sie so ausgibt wie heute.
public enum Role { ADMINISTRATOR, VERWALTUNG, MITGLIED, ZUSCHAUER }

public enum EinzelprobeStatus { STATTFINDEND, AUSGEFALLEN }

public enum TerminStatus { ANGEFRAGT, VERFUEGBARKEIT_WIRD_GEKLAERT, BESTAETIGT, DURCHGEFUEHRT, STORNIERT, ABGESCHLOSSEN }

public enum ZusageStatus { OFFEN, ZUGESAGT, ABGESAGT }

public enum NachrichtKanal { PUSH, EMAIL }

public enum Dokumentart { SPIELAUFTRAG, RECHNUNG }

public enum ZustellStatus { OFFEN, GESENDET, FEHLGESCHLAGEN, KEINE_ADRESSE }

public enum KundeStatus { ERSTANFRAGE, KUNDE }

public enum SpielauftragStatus { ERSTELLT, VERSENDET, UNTERSCHRIEBEN }

public enum Zahlungsart { BAR, UEBERWEISUNG }

public enum RechnungStatus { OFFEN, BEZAHLT, STORNIERT }

public enum ProtokollStufe { INFO, WARNUNG, FEHLER }

public enum ProtokollBereich { ANMELDUNG, BENUTZER, ERINNERUNGEN, NACHRICHTEN, MAIL, PUSH, SYSTEM }
