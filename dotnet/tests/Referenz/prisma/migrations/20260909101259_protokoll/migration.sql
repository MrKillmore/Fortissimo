-- CreateEnum
CREATE TYPE "ProtokollStufe" AS ENUM ('INFO', 'WARNUNG', 'FEHLER');

-- CreateEnum
CREATE TYPE "ProtokollBereich" AS ENUM ('ANMELDUNG', 'BENUTZER', 'ERINNERUNGEN', 'NACHRICHTEN', 'MAIL', 'PUSH', 'SYSTEM');

-- CreateTable
CREATE TABLE "Protokolleintrag" (
    "id" SERIAL NOT NULL,
    "zeitpunkt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "stufe" "ProtokollStufe" NOT NULL,
    "bereich" "ProtokollBereich" NOT NULL,
    "text" TEXT NOT NULL,
    "details" TEXT,
    "benutzer" TEXT,

    CONSTRAINT "Protokolleintrag_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE INDEX "Protokolleintrag_zeitpunkt_idx" ON "Protokolleintrag"("zeitpunkt");

-- CreateIndex
CREATE INDEX "Protokolleintrag_stufe_zeitpunkt_idx" ON "Protokolleintrag"("stufe", "zeitpunkt");
