-- CreateTable
CREATE TABLE "Dateianhang" (
    "id" SERIAL NOT NULL,
    "dateiname" TEXT NOT NULL,
    "mimeType" TEXT NOT NULL,
    "groesseBytes" INTEGER NOT NULL,
    "storageKey" TEXT NOT NULL,
    "kategorieId" INTEGER NOT NULL,
    "entityType" TEXT,
    "entityId" INTEGER,
    "hochgeladenVonUserId" INTEGER,
    "hochgeladenAm" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Dateianhang_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "Dateianhang_storageKey_key" ON "Dateianhang"("storageKey");

-- CreateIndex
CREATE INDEX "Dateianhang_entityType_entityId_idx" ON "Dateianhang"("entityType", "entityId");

-- AddForeignKey
ALTER TABLE "Dateianhang" ADD CONSTRAINT "Dateianhang_kategorieId_fkey" FOREIGN KEY ("kategorieId") REFERENCES "StammdatenWert"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Dateianhang" ADD CONSTRAINT "Dateianhang_hochgeladenVonUserId_fkey" FOREIGN KEY ("hochgeladenVonUserId") REFERENCES "User"("id") ON DELETE SET NULL ON UPDATE CASCADE;
