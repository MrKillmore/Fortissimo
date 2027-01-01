-- CreateEnum
CREATE TYPE "TerminStatus" AS ENUM ('ANGEFRAGT', 'VERFUEGBARKEIT_WIRD_GEKLAERT', 'BESTAETIGT', 'DURCHGEFUEHRT', 'STORNIERT');

-- CreateEnum
CREATE TYPE "ZusageStatus" AS ENUM ('OFFEN', 'ZUGESAGT', 'ABGESAGT');

-- CreateTable
CREATE TABLE "Terminart" (
    "id" SERIAL NOT NULL,
    "wert" TEXT NOT NULL,
    "sortierung" INTEGER NOT NULL DEFAULT 0,
    "aktiv" BOOLEAN NOT NULL DEFAULT true,
    "preisvorschlagCent" INTEGER,

    CONSTRAINT "Terminart_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "TerminartMindestbesetzung" (
    "id" SERIAL NOT NULL,
    "terminartId" INTEGER NOT NULL,
    "instrumententypId" INTEGER NOT NULL,
    "stimme" INTEGER NOT NULL,
    "anzahl" INTEGER NOT NULL,

    CONSTRAINT "TerminartMindestbesetzung_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "Termin" (
    "id" SERIAL NOT NULL,
    "bezeichnung" TEXT NOT NULL,
    "datum" TIMESTAMP(3) NOT NULL,
    "terminartId" INTEGER NOT NULL,
    "preisCent" INTEGER,
    "status" "TerminStatus" NOT NULL DEFAULT 'ANGEFRAGT',
    "oeffentlichSichtbar" BOOLEAN NOT NULL DEFAULT false,
    "auftrittsort" TEXT,
    "auftrittsortUhrzeit" TEXT,
    "treffpunkt" TEXT,
    "treffpunktUhrzeit" TEXT,
    "dauerGesamtMinuten" INTEGER,
    "dauerAuftrittMinuten" INTEGER,
    "ablaufplan" TEXT,
    "zusageAblaufdatum" TIMESTAMP(3),
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Termin_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "TerminMindestbesetzung" (
    "id" SERIAL NOT NULL,
    "terminId" INTEGER NOT NULL,
    "instrumententypId" INTEGER NOT NULL,
    "stimme" INTEGER NOT NULL,
    "anzahl" INTEGER NOT NULL,

    CONSTRAINT "TerminMindestbesetzung_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "TerminZusage" (
    "id" SERIAL NOT NULL,
    "terminId" INTEGER NOT NULL,
    "mitgliedId" INTEGER NOT NULL,
    "status" "ZusageStatus" NOT NULL DEFAULT 'OFFEN',

    CONSTRAINT "TerminZusage_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "TerminAnwesenheit" (
    "id" SERIAL NOT NULL,
    "terminId" INTEGER NOT NULL,
    "mitgliedId" INTEGER NOT NULL,

    CONSTRAINT "TerminAnwesenheit_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "TerminZusage_terminId_mitgliedId_key" ON "TerminZusage"("terminId", "mitgliedId");

-- CreateIndex
CREATE UNIQUE INDEX "TerminAnwesenheit_terminId_mitgliedId_key" ON "TerminAnwesenheit"("terminId", "mitgliedId");

-- AddForeignKey
ALTER TABLE "TerminartMindestbesetzung" ADD CONSTRAINT "TerminartMindestbesetzung_terminartId_fkey" FOREIGN KEY ("terminartId") REFERENCES "Terminart"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminartMindestbesetzung" ADD CONSTRAINT "TerminartMindestbesetzung_instrumententypId_fkey" FOREIGN KEY ("instrumententypId") REFERENCES "Instrumententyp"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Termin" ADD CONSTRAINT "Termin_terminartId_fkey" FOREIGN KEY ("terminartId") REFERENCES "Terminart"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminMindestbesetzung" ADD CONSTRAINT "TerminMindestbesetzung_terminId_fkey" FOREIGN KEY ("terminId") REFERENCES "Termin"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminMindestbesetzung" ADD CONSTRAINT "TerminMindestbesetzung_instrumententypId_fkey" FOREIGN KEY ("instrumententypId") REFERENCES "Instrumententyp"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminZusage" ADD CONSTRAINT "TerminZusage_terminId_fkey" FOREIGN KEY ("terminId") REFERENCES "Termin"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminZusage" ADD CONSTRAINT "TerminZusage_mitgliedId_fkey" FOREIGN KEY ("mitgliedId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminAnwesenheit" ADD CONSTRAINT "TerminAnwesenheit_terminId_fkey" FOREIGN KEY ("terminId") REFERENCES "Termin"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "TerminAnwesenheit" ADD CONSTRAINT "TerminAnwesenheit_mitgliedId_fkey" FOREIGN KEY ("mitgliedId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
