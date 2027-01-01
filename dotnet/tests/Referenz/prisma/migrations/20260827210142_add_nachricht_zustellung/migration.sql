-- CreateEnum
CREATE TYPE "ZustellStatus" AS ENUM ('OFFEN', 'GESENDET', 'FEHLGESCHLAGEN', 'KEINE_ADRESSE');

-- AlterTable
ALTER TABLE "Nachricht" ADD COLUMN     "zustellungBeendetAm" TIMESTAMP(3),
ADD COLUMN     "zustellungGestartetAm" TIMESTAMP(3);

-- CreateTable
CREATE TABLE "NachrichtZustellung" (
    "id" SERIAL NOT NULL,
    "nachrichtId" INTEGER NOT NULL,
    "mitgliedId" INTEGER NOT NULL,
    "kanal" "NachrichtKanal" NOT NULL,
    "adresse" TEXT,
    "status" "ZustellStatus" NOT NULL DEFAULT 'OFFEN',
    "fehlertext" TEXT,
    "versuchtAm" TIMESTAMP(3),
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "NachrichtZustellung_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE INDEX "NachrichtZustellung_nachrichtId_idx" ON "NachrichtZustellung"("nachrichtId");

-- AddForeignKey
ALTER TABLE "NachrichtZustellung" ADD CONSTRAINT "NachrichtZustellung_nachrichtId_fkey" FOREIGN KEY ("nachrichtId") REFERENCES "Nachricht"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "NachrichtZustellung" ADD CONSTRAINT "NachrichtZustellung_mitgliedId_fkey" FOREIGN KEY ("mitgliedId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
