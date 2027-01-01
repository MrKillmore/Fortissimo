namespace Fortissimo.Api.Mail;

/// Wohin ausgehende Post geht. Gesetzt ueber `MAIL_MODUS` in der `.env`.
public enum MailModus
{
    /// An den eigentlichen Empfaenger - der Normalfall eines echten Wirkbetriebs.
    Normal,

    /// Alles an eine feste Adresse (`MAIL_UMLEITUNG_AN`), der eigentliche Empfaenger
    /// steht im Betreff. Fuer Installationen, auf denen mit echten Daten geuebt wird.
    Umleitung,

    /// Nichts verlaesst den Server. Jeder Versuch landet im Ereignisprotokoll.
    Aus,
}
