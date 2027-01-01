-- Automatisch erzeugte Nachrichten (Erinnerungen) haben keinen menschlichen Absender.
ALTER TABLE "Nachricht" ALTER COLUMN "erstelltVonUserId" DROP NOT NULL;

-- Einmalige Erinnerung kurz vor dem Termin. Ein Feld am Termin und kein Eintrag in
-- ZusageErinnerung: ein einzelnes Ereignis je Termin, keine wiederkehrende Mahnung.
ALTER TABLE "Termin" ADD COLUMN "erinnerungVorTerminGesendetAm" TIMESTAMP(3);

-- Wann fuer eine offene Zusage zuletzt gemahnt wurde. Pro Zusage, nicht pro Mitglied:
-- die Staffelung haengt an der Frist des jeweiligen Termins.
CREATE TABLE "ZusageErinnerung" (
    "id" SERIAL NOT NULL,
    "terminZusageId" INTEGER NOT NULL,
    "gesendetAm" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "ZusageErinnerung_pkey" PRIMARY KEY ("id")
);

CREATE INDEX "ZusageErinnerung_terminZusageId_idx" ON "ZusageErinnerung"("terminZusageId");

ALTER TABLE "ZusageErinnerung" ADD CONSTRAINT "ZusageErinnerung_terminZusageId_fkey"
    FOREIGN KEY ("terminZusageId") REFERENCES "TerminZusage"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- Die Beziehung ist jetzt optional: Prisma erwartet dafuer ON DELETE SET NULL statt
-- RESTRICT. Ohne diesen Schritt weicht die Datenbank dauerhaft vom Schema ab.
ALTER TABLE "Nachricht" DROP CONSTRAINT "Nachricht_erstelltVonUserId_fkey";
ALTER TABLE "Nachricht" ADD CONSTRAINT "Nachricht_erstelltVonUserId_fkey"
    FOREIGN KEY ("erstelltVonUserId") REFERENCES "User"("id") ON DELETE SET NULL ON UPDATE CASCADE;
