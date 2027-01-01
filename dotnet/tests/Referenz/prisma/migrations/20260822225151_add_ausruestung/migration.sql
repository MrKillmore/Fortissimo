-- CreateTable
CREATE TABLE "Ausruestungsgegenstand" (
    "id" SERIAL NOT NULL,
    "ausruestungstypId" INTEGER NOT NULL,
    "instrumententypId" INTEGER,
    "auspraegung" TEXT,
    "inventarnummer" TEXT,
    "anschaffungsdatum" TIMESTAMP(3),
    "anschaffungspreisCent" INTEGER,
    "ausgegebenAnMitgliedId" INTEGER,
    "ausgabedatum" TIMESTAMP(3),
    "ausgemustert" BOOLEAN NOT NULL DEFAULT false,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Ausruestungsgegenstand_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "Ausruestungsgegenstand_inventarnummer_key" ON "Ausruestungsgegenstand"("inventarnummer");

-- AddForeignKey
ALTER TABLE "Ausruestungsgegenstand" ADD CONSTRAINT "Ausruestungsgegenstand_ausruestungstypId_fkey" FOREIGN KEY ("ausruestungstypId") REFERENCES "StammdatenWert"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Ausruestungsgegenstand" ADD CONSTRAINT "Ausruestungsgegenstand_instrumententypId_fkey" FOREIGN KEY ("instrumententypId") REFERENCES "Instrumententyp"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Ausruestungsgegenstand" ADD CONSTRAINT "Ausruestungsgegenstand_ausgegebenAnMitgliedId_fkey" FOREIGN KEY ("ausgegebenAnMitgliedId") REFERENCES "Mitglied"("id") ON DELETE SET NULL ON UPDATE CASCADE;
