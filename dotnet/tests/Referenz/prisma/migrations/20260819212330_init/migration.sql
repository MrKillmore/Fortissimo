-- CreateEnum
CREATE TYPE "Role" AS ENUM ('ADMINISTRATOR', 'VERWALTUNG', 'MITGLIED', 'ZUSCHAUER');

-- CreateTable
CREATE TABLE "User" (
    "id" SERIAL NOT NULL,
    "email" TEXT NOT NULL,
    "passwordHash" TEXT NOT NULL,
    "role" "Role" NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "User_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "StammdatenKategorie" (
    "id" SERIAL NOT NULL,
    "key" TEXT NOT NULL,
    "label" TEXT NOT NULL,

    CONSTRAINT "StammdatenKategorie_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "StammdatenWert" (
    "id" SERIAL NOT NULL,
    "kategorieId" INTEGER NOT NULL,
    "wert" TEXT NOT NULL,
    "sortierung" INTEGER NOT NULL DEFAULT 0,
    "aktiv" BOOLEAN NOT NULL DEFAULT true,

    CONSTRAINT "StammdatenWert_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "User_email_key" ON "User"("email");

-- CreateIndex
CREATE UNIQUE INDEX "StammdatenKategorie_key_key" ON "StammdatenKategorie"("key");

-- AddForeignKey
ALTER TABLE "StammdatenWert" ADD CONSTRAINT "StammdatenWert_kategorieId_fkey" FOREIGN KEY ("kategorieId") REFERENCES "StammdatenKategorie"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
