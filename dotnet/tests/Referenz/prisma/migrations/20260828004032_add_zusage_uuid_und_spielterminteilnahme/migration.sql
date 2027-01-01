-- Nimmt an Spielterminen teil (aktiver Musiker). Vorbelegt mit true, damit ein
-- neues Feld bestehende Mitglieder nicht stillschweigend aus allen Terminen nimmt.
ALTER TABLE "Mitglied" ADD COLUMN "nimmtAnSpielterminenTeil" BOOLEAN NOT NULL DEFAULT true;

-- UUID je Zusagesatz; sie traegt spaeter den Antwort-Link aus der Erinnerungsmail.
-- Prisma erzeugt @default(uuid()) im Client und nicht in der Datenbank - bestehende
-- Zeilen muessen deshalb hier befuellt werden, bevor NOT NULL und der eindeutige
-- Index greifen koennen. gen_random_uuid() ist seit PostgreSQL 13 eingebaut und
-- liefert eine Zufalls-UUID (v4); zeitbasierte UUIDs waeren in Teilen vorhersagbar.
ALTER TABLE "TerminZusage" ADD COLUMN "uuid" TEXT;
UPDATE "TerminZusage" SET "uuid" = gen_random_uuid()::text WHERE "uuid" IS NULL;
ALTER TABLE "TerminZusage" ALTER COLUMN "uuid" SET NOT NULL;
CREATE UNIQUE INDEX "TerminZusage_uuid_key" ON "TerminZusage"("uuid");
