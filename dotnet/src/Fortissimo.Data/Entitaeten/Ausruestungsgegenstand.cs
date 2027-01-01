using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Ausruestungsgegenstand
{
    public int Id { get; set; }

    public int AusruestungstypId { get; set; }

    public int? InstrumententypId { get; set; }

    public string? Auspraegung { get; set; }

    public string? Inventarnummer { get; set; }

    public DateTime? Anschaffungsdatum { get; set; }

    public int? AnschaffungspreisCent { get; set; }

    public int? AusgegebenAnMitgliedId { get; set; }

    public DateTime? Ausgabedatum { get; set; }

    public bool Ausgemustert { get; set; }

    public DateTime CreatedAt { get; set; }

    /// Der Schluessel aus dem Altsystem (T_INVENTAR.INVENTAR_ID). Traegt die Uebernahme:
    /// Ein zweiter Importlauf findet den Gegenstand daran wieder und aktualisiert ihn,
    /// statt ihn ein zweites Mal anzulegen. Selbst angelegte Gegenstaende haben keinen.
    public long? AltId { get; set; }

    public virtual Mitglied? AusgegebenAnMitglied { get; set; }

    public virtual StammdatenWert Ausruestungstyp { get; set; } = null!;

    public virtual Instrumententyp? Instrumententyp { get; set; }
}
