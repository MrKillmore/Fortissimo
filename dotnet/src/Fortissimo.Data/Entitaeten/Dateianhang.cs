using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Dateianhang
{
    public int Id { get; set; }

    public string Dateiname { get; set; } = null!;

    public string MimeType { get; set; } = null!;

    public int GroesseBytes { get; set; }

    public string StorageKey { get; set; } = null!;

    public int KategorieId { get; set; }

    public int? HochgeladenVonUserId { get; set; }

    public DateTime HochgeladenAm { get; set; }

    public virtual User? HochgeladenVonUser { get; set; }

    public virtual StammdatenWert Kategorie { get; set; } = null!;

    /// Woran diese Datei haengt - seit v3.1.0 beliebig viele Datensaetze, vorher genau
    /// einer ueber die Spalten `entityType`/`entityId`. Leer heisst: freier Ablagebereich.
    public virtual ICollection<DateianhangVerknuepfung> Verknuepfungen { get; set; } = new List<DateianhangVerknuepfung>();

    public virtual ICollection<Rechnung> Rechnung { get; set; } = new List<Rechnung>();

    public virtual ICollection<Spielauftrag> Spielauftrag { get; set; } = new List<Spielauftrag>();

    public virtual ICollection<Vereinsdaten> Vereinsdaten { get; set; } = new List<Vereinsdaten>();
}
