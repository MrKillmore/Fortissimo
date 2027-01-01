-- CreateEnum
CREATE TYPE "KundeStatus" AS ENUM ('ERSTANFRAGE', 'KUNDE');

-- CreateEnum
CREATE TYPE "SpielauftragStatus" AS ENUM ('ERSTELLT', 'VERSENDET', 'UNTERSCHRIEBEN');

-- CreateEnum
CREATE TYPE "Zahlungsart" AS ENUM ('BAR', 'UEBERWEISUNG');

-- CreateEnum
CREATE TYPE "RechnungStatus" AS ENUM ('OFFEN', 'BEZAHLT', 'STORNIERT');

-- AlterTable
ALTER TABLE "Termin" ADD COLUMN     "kundeId" INTEGER;

-- CreateTable
CREATE TABLE "Kunde" (
    "id" SERIAL NOT NULL,
    "name" TEXT NOT NULL,
    "ansprechpartner" TEXT,
    "strasse" TEXT,
    "plz" TEXT,
    "ort" TEXT,
    "telefon" TEXT,
    "email" TEXT,
    "status" "KundeStatus" NOT NULL DEFAULT 'ERSTANFRAGE',
    "standardAuftrittsort" TEXT,
    "standardAuftrittsortUhrzeit" TEXT,
    "standardTreffpunkt" TEXT,
    "standardTreffpunktUhrzeit" TEXT,
    "standardAblaufplan" TEXT,
    "standardDauerGesamtMinuten" INTEGER,
    "standardDauerAuftrittMinuten" INTEGER,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Kunde_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "Spielauftrag" (
    "id" SERIAL NOT NULL,
    "terminId" INTEGER NOT NULL,
    "status" "SpielauftragStatus" NOT NULL DEFAULT 'ERSTELLT',
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Spielauftrag_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "Rechnung" (
    "id" SERIAL NOT NULL,
    "terminId" INTEGER NOT NULL,
    "betragCent" INTEGER NOT NULL,
    "steuersatzProzent" INTEGER NOT NULL DEFAULT 19,
    "steuerbetragCent" INTEGER NOT NULL,
    "zahlungsart" "Zahlungsart",
    "status" "RechnungStatus" NOT NULL DEFAULT 'OFFEN',
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Rechnung_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "Spielauftrag_terminId_key" ON "Spielauftrag"("terminId");

-- CreateIndex
CREATE UNIQUE INDEX "Rechnung_terminId_key" ON "Rechnung"("terminId");

-- AddForeignKey
ALTER TABLE "Termin" ADD CONSTRAINT "Termin_kundeId_fkey" FOREIGN KEY ("kundeId") REFERENCES "Kunde"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Spielauftrag" ADD CONSTRAINT "Spielauftrag_terminId_fkey" FOREIGN KEY ("terminId") REFERENCES "Termin"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Rechnung" ADD CONSTRAINT "Rechnung_terminId_fkey" FOREIGN KEY ("terminId") REFERENCES "Termin"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
