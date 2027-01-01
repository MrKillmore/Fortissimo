-- CreateTable
CREATE TABLE "Erziehungsberechtigung" (
    "id" SERIAL NOT NULL,
    "kindId" INTEGER NOT NULL,
    "erziehungsberechtigterId" INTEGER NOT NULL,

    CONSTRAINT "Erziehungsberechtigung_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "Erziehungsberechtigung_kindId_erziehungsberechtigterId_key" ON "Erziehungsberechtigung"("kindId", "erziehungsberechtigterId");

-- AddForeignKey
ALTER TABLE "Erziehungsberechtigung" ADD CONSTRAINT "Erziehungsberechtigung_kindId_fkey" FOREIGN KEY ("kindId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Erziehungsberechtigung" ADD CONSTRAINT "Erziehungsberechtigung_erziehungsberechtigterId_fkey" FOREIGN KEY ("erziehungsberechtigterId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
