namespace Fortissimo.Data.Entitaeten;

/// An welchen Probenreihen ein Mitglied teilnimmt. Bis zum 2026-09-15 war das ein einzelnes
/// Feld `Mitglied.probenreiheId` - das traf die Ausbilder nicht: Sie sind auf der
/// Anfaengerprobe UND auf der Hauptprobe.
public partial class MitgliedProbenreihe
{
    public int Id { get; set; }

    public int MitgliedId { get; set; }

    public int ProbenreiheId { get; set; }

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual Probenreihe Probenreihe { get; set; } = null!;
}
