using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Vereinsdaten
{
    // Singleton-Tabelle: die Anwendung setzt die Id immer selbst auf 1
    // (kein DB-generierter Wert, siehe ValueGeneratedNever im DbContext).
    public int Id { get; set; } = 1;

    public string Name { get; set; } = null!;

    public string? Strasse { get; set; }

    public string? Plz { get; set; }

    public string? Ort { get; set; }

    public string? Telefon { get; set; }

    public string? Email { get; set; }

    public string? Webseite { get; set; }

    public string? Steuernummer { get; set; }

    public string? UstIdNr { get; set; }

    public bool Kleinunternehmer { get; set; }

    public string? BankName { get; set; }

    public string? Iban { get; set; }

    public string? Bic { get; set; }

    public string? VertretenDurch { get; set; }

    // Frei formulierte Zeilen unter den Pflichtangaben im Fuss von Spielauftrag und
    // Rechnung (Wunsch des Nutzers vom 2026-09-20: "eine globale Fusszeile - editierbar").
    // Mehrzeilig; jede Zeile wird zu einer Fusszeile.
    public string? Druckfusszeile { get; set; }

    public int? LogoDateianhangId { get; set; }

    /// <summary>Gets or sets the years of membership that count as an anniversary.</summary>
    /// <remarks>Set on the options page; an empty array means that there are no anniversaries.</remarks>
    public int[] Jubilaeumsjahre { get; set; } = [5, 10, 25, 50];

    public DateTime AktualisiertAm { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `0` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public int UmsatzsteuerProzent { get; set; } = 7;

    public virtual Dateianhang? LogoDateianhang { get; set; }
}
