ALTER TABLE "Musikstueck" ADD COLUMN "altId" BIGINT;
CREATE UNIQUE INDEX "Musikstueck_altId_key" ON "Musikstueck"("altId");
