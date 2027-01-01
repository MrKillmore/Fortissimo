-- CreateEnum
CREATE TYPE "NachrichtKanal" AS ENUM ('PUSH', 'EMAIL');

-- CreateTable
CREATE TABLE "Nachricht" (
    "id" SERIAL NOT NULL,
    "betreff" TEXT NOT NULL,
    "text" TEXT NOT NULL,
    "kanaele" "NachrichtKanal"[],
    "erstelltVonUserId" INTEGER NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "Nachricht_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "NachrichtEmpfaenger" (
    "id" SERIAL NOT NULL,
    "nachrichtId" INTEGER NOT NULL,
    "mitgliedId" INTEGER NOT NULL,

    CONSTRAINT "NachrichtEmpfaenger_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "NachrichtEmpfaenger_nachrichtId_mitgliedId_key" ON "NachrichtEmpfaenger"("nachrichtId", "mitgliedId");

-- AddForeignKey
ALTER TABLE "Nachricht" ADD CONSTRAINT "Nachricht_erstelltVonUserId_fkey" FOREIGN KEY ("erstelltVonUserId") REFERENCES "User"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "NachrichtEmpfaenger" ADD CONSTRAINT "NachrichtEmpfaenger_nachrichtId_fkey" FOREIGN KEY ("nachrichtId") REFERENCES "Nachricht"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "NachrichtEmpfaenger" ADD CONSTRAINT "NachrichtEmpfaenger_mitgliedId_fkey" FOREIGN KEY ("mitgliedId") REFERENCES "Mitglied"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
