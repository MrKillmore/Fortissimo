-- CreateTable
CREATE TABLE "Instrumententyp" (
    "id" SERIAL NOT NULL,
    "wert" TEXT NOT NULL,
    "sortierung" INTEGER NOT NULL DEFAULT 0,
    "aktiv" BOOLEAN NOT NULL DEFAULT true,

    CONSTRAINT "Instrumententyp_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "InstrumententypVortragsart" (
    "instrumententypId" INTEGER NOT NULL,
    "vortragsartId" INTEGER NOT NULL,

    CONSTRAINT "InstrumententypVortragsart_pkey" PRIMARY KEY ("instrumententypId","vortragsartId")
);

-- CreateTable
CREATE TABLE "Instrumentenzuordnung" (
    "id" SERIAL NOT NULL,
    "mitgliedId" INTEGER NOT NULL,
    "vortragsartId" INTEGER NOT NULL,
    "instrumententypId" INTEGER NOT NULL,
    "stimme" INTEGER NOT NULL,

    CONSTRAINT "Instrumentenzuordnung_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "Instrumentenzuordnung_mitgliedId_vortragsartId_key" ON "Instrumentenzuordnung"("mitgliedId", "vortragsartId");

-- AddForeignKey
ALTER TABLE "InstrumententypVortragsart" ADD CONSTRAINT "InstrumententypVortragsart_instrumententypId_fkey" FOREIGN KEY ("instrumententypId") REFERENCES "Instrumententyp"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "InstrumententypVortragsart" ADD CONSTRAINT "InstrumententypVortragsart_vortragsartId_fkey" FOREIGN KEY ("vortragsartId") REFERENCES "StammdatenWert"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Instrumentenzuordnung" ADD CONSTRAINT "Instrumentenzuordnung_mitgliedId_fkey" FOREIGN KEY ("mitgliedId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Instrumentenzuordnung" ADD CONSTRAINT "Instrumentenzuordnung_vortragsartId_fkey" FOREIGN KEY ("vortragsartId") REFERENCES "StammdatenWert"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Instrumentenzuordnung" ADD CONSTRAINT "Instrumentenzuordnung_instrumententypId_fkey" FOREIGN KEY ("instrumententypId") REFERENCES "Instrumententyp"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
