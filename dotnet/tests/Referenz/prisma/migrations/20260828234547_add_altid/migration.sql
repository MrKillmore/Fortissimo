-- Schluessel aus dem Altsystem. Macht die Uebernahme wiederholbar (ein zweiter
-- Lauf aktualisiert, statt zu doppeln) und laesst spaeter erkennen, woher ein
-- Datensatz stammt.
ALTER TABLE "Mitglied" ADD COLUMN "altId" BIGINT;
ALTER TABLE "Kunde" ADD COLUMN "altId" BIGINT;
ALTER TABLE "Termin" ADD COLUMN "altId" BIGINT;

CREATE UNIQUE INDEX "Mitglied_altId_key" ON "Mitglied"("altId");
CREATE UNIQUE INDEX "Kunde_altId_key" ON "Kunde"("altId");
CREATE UNIQUE INDEX "Termin_altId_key" ON "Termin"("altId");
