-- CreateEnum
CREATE TYPE "EinzelprobeStatus" AS ENUM ('STATTFINDEND', 'AUSGEFALLEN');

-- DropForeignKey
ALTER TABLE "Mitglied" DROP CONSTRAINT "Mitglied_probenreiheId_fkey";

-- Bestehende Probenreihen-Zuordnungen leeren: sie referenzierten die alte
-- StammdatenWert-Tabelle, die neue FK zeigt auf die noch leere Probenreihe-Tabelle.
UPDATE "Mitglied" SET "probenreiheId" = NULL;

-- CreateTable
CREATE TABLE "Probenreihe" (
    "id" SERIAL NOT NULL,
    "wert" TEXT NOT NULL,
    "wochentag" INTEGER,
    "startzeit" TEXT,
    "endzeit" TEXT,
    "probenort" TEXT,
    "sortierung" INTEGER NOT NULL DEFAULT 0,
    "aktiv" BOOLEAN NOT NULL DEFAULT true,

    CONSTRAINT "Probenreihe_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "Einzelprobe" (
    "id" SERIAL NOT NULL,
    "probenreiheId" INTEGER NOT NULL,
    "datum" TIMESTAMP(3) NOT NULL,
    "status" "EinzelprobeStatus" NOT NULL DEFAULT 'STATTFINDEND',
    "abweichenderProbenort" TEXT,
    "sonderausruestungsHinweis" TEXT,
    "probenplan" TEXT,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Einzelprobe_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "ProbenAnwesenheit" (
    "id" SERIAL NOT NULL,
    "einzelprobeId" INTEGER NOT NULL,
    "mitgliedId" INTEGER NOT NULL,

    CONSTRAINT "ProbenAnwesenheit_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "ProbenAnwesenheit_einzelprobeId_mitgliedId_key" ON "ProbenAnwesenheit"("einzelprobeId", "mitgliedId");

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_probenreiheId_fkey" FOREIGN KEY ("probenreiheId") REFERENCES "Probenreihe"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Einzelprobe" ADD CONSTRAINT "Einzelprobe_probenreiheId_fkey" FOREIGN KEY ("probenreiheId") REFERENCES "Probenreihe"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "ProbenAnwesenheit" ADD CONSTRAINT "ProbenAnwesenheit_einzelprobeId_fkey" FOREIGN KEY ("einzelprobeId") REFERENCES "Einzelprobe"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "ProbenAnwesenheit" ADD CONSTRAINT "ProbenAnwesenheit_mitgliedId_fkey" FOREIGN KEY ("mitgliedId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- Verwaiste Stammdaten-Kategorie "probenreihen" aufräumen: wird seit diesem
-- Modul nicht mehr generisch gepflegt (siehe Probenreihe-Modell).
DELETE FROM "StammdatenWert" WHERE "kategorieId" IN (SELECT "id" FROM "StammdatenKategorie" WHERE "key" = 'probenreihen');
DELETE FROM "StammdatenKategorie" WHERE "key" = 'probenreihen';
