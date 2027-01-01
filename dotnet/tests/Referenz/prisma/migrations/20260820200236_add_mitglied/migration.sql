-- CreateTable
CREATE TABLE "Mitglied" (
    "id" SERIAL NOT NULL,
    "mitgliedsnummer" TEXT,
    "anredeId" INTEGER,
    "vorname" TEXT NOT NULL,
    "nachname" TEXT NOT NULL,
    "geschlechtId" INTEGER,
    "geburtsdatum" TIMESTAMP(3),
    "strasse" TEXT,
    "plz" TEXT,
    "ort" TEXT,
    "telefon" TEXT,
    "email" TEXT,
    "mitgliedsstatusId" INTEGER NOT NULL,
    "eintrittsdatum" TIMESTAMP(3),
    "austrittsdatum" TIMESTAMP(3),
    "registerId" INTEGER,
    "probenreiheId" INTEGER,
    "istAusbilder" BOOLEAN NOT NULL DEFAULT false,
    "userId" INTEGER,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Mitglied_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "Mitglied_mitgliedsnummer_key" ON "Mitglied"("mitgliedsnummer");

-- CreateIndex
CREATE UNIQUE INDEX "Mitglied_userId_key" ON "Mitglied"("userId");

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_anredeId_fkey" FOREIGN KEY ("anredeId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_geschlechtId_fkey" FOREIGN KEY ("geschlechtId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_mitgliedsstatusId_fkey" FOREIGN KEY ("mitgliedsstatusId") REFERENCES "StammdatenWert"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_registerId_fkey" FOREIGN KEY ("registerId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_probenreiheId_fkey" FOREIGN KEY ("probenreiheId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_userId_fkey" FOREIGN KEY ("userId") REFERENCES "User"("id") ON DELETE SET NULL ON UPDATE CASCADE;
