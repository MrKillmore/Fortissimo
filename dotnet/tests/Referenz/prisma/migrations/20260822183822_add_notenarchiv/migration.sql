-- CreateTable
CREATE TABLE "Musikstueck" (
    "id" SERIAL NOT NULL,
    "titel" TEXT NOT NULL,
    "komponist" TEXT,
    "genreId" INTEGER,
    "vortragsartId" INTEGER NOT NULL,
    "repertoire" BOOLEAN NOT NULL DEFAULT false,
    "schwierigkeitsgrad" INTEGER,
    "dauerMinuten" INTEGER,
    "taktart" TEXT,
    "tonart" TEXT,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Musikstueck_pkey" PRIMARY KEY ("id")
);

-- AddForeignKey
ALTER TABLE "Musikstueck" ADD CONSTRAINT "Musikstueck_genreId_fkey" FOREIGN KEY ("genreId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Musikstueck" ADD CONSTRAINT "Musikstueck_vortragsartId_fkey" FOREIGN KEY ("vortragsartId") REFERENCES "StammdatenWert"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
