using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Druckvorlage
{
    public int Id { get; set; }

    public Dokumentart Dokumentart { get; set; }

    public string? Einleitung { get; set; }

    public string? Schluss { get; set; }

    /// <summary>
    /// Betreff und Text der E-Mail, mit der das Dokument an den Kunden geht - seit
    /// v3.1.15 pflegbar statt fest im Code (Wunsch des Nutzers vom 2026-09-16).
    ///
    /// **Anders als Einleitung/Schluss brauchen diese beiden Platzhalter:** Eine Mail ohne
    /// Terminbezeichnung und Datum wäre unbrauchbar, und der Anlass wechselt mit jedem
    /// Versand. Welche es gibt, steht in `Mailtextvorlage`.
    ///
    /// Bleibt eines leer, nimmt der Versand den eingebauten Standardtext - eine leere Mail
    /// an einen Kunden wäre schlimmer als eine unveränderte.
    /// </summary>
    public string? MailBetreff { get; set; }

    public string? MailText { get; set; }
}
