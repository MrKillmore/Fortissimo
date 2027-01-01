CREATE TYPE "Dokumentart" AS ENUM ('SPIELAUFTRAG', 'RECHNUNG');

-- Der Briefkopf des Vereins: genau ein Datensatz (id = 1). Ein eigenes Modell
-- statt Schluessel-Wert-Paaren, weil die Felder feste Bedeutung und teils
-- Pflichtcharakter haben (Steuernummer auf der Rechnung).
CREATE TABLE "Vereinsdaten" (
    "id" INTEGER NOT NULL DEFAULT 1,
    "name" TEXT NOT NULL,
    "strasse" TEXT,
    "plz" TEXT,
    "ort" TEXT,
    "telefon" TEXT,
    "email" TEXT,
    "webseite" TEXT,
    "steuernummer" TEXT,
    "ustIdNr" TEXT,
    "kleinunternehmer" BOOLEAN NOT NULL DEFAULT false,
    "bankName" TEXT,
    "iban" TEXT,
    "bic" TEXT,
    "vertretenDurch" TEXT,
    "logoDateianhangId" INTEGER,
    "aktualisiertAm" TIMESTAMP(3) NOT NULL,

    CONSTRAINT "Vereinsdaten_pkey" PRIMARY KEY ("id")
);

ALTER TABLE "Vereinsdaten" ADD CONSTRAINT "Vereinsdaten_logoDateianhangId_fkey"
    FOREIGN KEY ("logoDateianhangId") REFERENCES "Dateianhang"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- Die frei formulierbaren Teile eines Formulars.
CREATE TABLE "Druckvorlage" (
    "id" SERIAL NOT NULL,
    "dokumentart" "Dokumentart" NOT NULL,
    "einleitung" TEXT,
    "schluss" TEXT,

    CONSTRAINT "Druckvorlage_pkey" PRIMARY KEY ("id")
);

CREATE UNIQUE INDEX "Druckvorlage_dokumentart_key" ON "Druckvorlage"("dokumentart");
