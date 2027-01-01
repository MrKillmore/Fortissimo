namespace Fortissimo.Data;

/// <summary>Provides the file category values the application itself files documents under.</summary>
/// <remarks>
/// <see cref="Seed"/> creates them at every start: without them, creating an invoice or an
/// engagement contract fails.
/// </remarks>
public static class Dateikategorien
{
    /// <summary>Represents the category of engagement contracts.</summary>
    public const string Dokument = "Dokument";

    /// <summary>Represents the category of invoices.</summary>
    public const string Rechnung = "Rechnung";
}
