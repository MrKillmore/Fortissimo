using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Terminart
{
    public int Id { get; set; }

    public string Wert { get; set; } = null!;

    public int Sortierung { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public bool Aktiv { get; set; } = true;

    public int? PreisvorschlagCent { get; set; }

    public bool FuerStatistik { get; set; } = true;

    /// Die Vortragsart, in der Termine dieser Art gespielt werden - ein StammdatenWert der
    /// Kategorie "vortragsarten". OPTIONAL, und zwar absichtlich: Ein Pflichtfeld braeuchte
    /// fuer jede bestehende Terminart vorab einen Wert. Fehlt sie, sagt die Oberflaeche das
    /// im Klartext, statt eine Vortragsart zu raten.
    ///
    /// Sie bindet den Termin an die Instrumentenzuordnungen der Mitglieder, die ebenfalls je
    /// Vortragsart gefuehrt werden (Instrumentenzuordnung.VortragsartId) - erst damit laesst
    /// sich zu einem Termin sagen, WER auf welchem Instrument zugesagt hat.
    public int? VortragsartId { get; set; }

    public virtual ICollection<Termin> Termin { get; set; } = new List<Termin>();

    public virtual ICollection<TerminartMindestbesetzung> TerminartMindestbesetzung { get; set; } = new List<TerminartMindestbesetzung>();

    public virtual StammdatenWert? Vortragsart { get; set; }
}
