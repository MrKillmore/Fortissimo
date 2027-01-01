using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Rechnung
{
    public int Id { get; set; }

    public int TerminId { get; set; }

    /// <summary>
    /// Die Rechnungsnummer, wie sie auf dem Dokument steht: Termin-Id, dann dreistellig
    /// die laufende Nummer der Rechnung zu diesem Termin - „3778001".
    ///
    /// **Gespeichert und nicht berechnet.** Eine aus „Anzahl Rechnungen zu diesem Termin"
    /// abgeleitete Nummer verschöbe sich, sobald eine frühere Rechnung wegfällt: Aus der
    /// zweiten würde die erste, und zwei Dokumente trügen nacheinander dieselbe Nummer.
    /// Eine Rechnungsnummer muss einmalig und unveränderlich sein (§14 UStG), deshalb
    /// steht sie hier fest und wird nur beim Anlegen einmal vergeben.
    ///
    /// Nullbar, weil es die Spalte für Rechnungen aus der Zeit davor erst seit v3.1.15
    /// gibt; die Migration füllt sie für den Bestand nach.
    /// </summary>
    public string? Rechnungsnummer { get; set; }

    public int BruttoCent { get; set; }

    public int SteuersatzProzent { get; set; }

    public int SteuerbetragCent { get; set; }

    public Zahlungsart? Zahlungsart { get; set; }

    public RechnungStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? VersendetAm { get; set; }

    public string? VersendetAn { get; set; }

    public int? DateianhangId { get; set; }

    public virtual Dateianhang? Dateianhang { get; set; }

    public virtual Termin Termin { get; set; } = null!;
}
