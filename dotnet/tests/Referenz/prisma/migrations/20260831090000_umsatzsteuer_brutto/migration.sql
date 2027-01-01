-- Der Steuersatz wird zum Vereinsparameter. Voreinstellung 7 %: Auftritte eines
-- Spielmannszugs fallen in der Regel unter den ermaessigten Satz (§ 12 Abs. 2 UStG).
ALTER TABLE "Vereinsdaten" ADD COLUMN "umsatzsteuerProzent" INTEGER NOT NULL DEFAULT 7;

-- Der Terminpreis ist ein Bruttopreis: die Rechnung haelt ab jetzt den Endbetrag
-- fest und rechnet die Steuer heraus, statt sie aufzuschlagen.
ALTER TABLE "Rechnung" RENAME COLUMN "betragCent" TO "bruttoCent";

-- Bestandsrechnungen: dort stand im Feld der Nettobetrag, der Bruttobetrag war
-- netto + Steuer. Beide Werte bleiben damit unveraendert - eine bereits
-- versendete Rechnung darf sich nicht nachtraeglich verschieben.
UPDATE "Rechnung" SET "bruttoCent" = "bruttoCent" + "steuerbetragCent";

-- Der Satz wird nicht mehr vorbelegt, sondern beim Erzeugen aus den Vereinsdaten
-- uebernommen und hier festgeschrieben.
ALTER TABLE "Rechnung" ALTER COLUMN "steuersatzProzent" DROP DEFAULT;

-- Spielauftrag und Rechnung merken sich ihr PDF. Es liegt ab jetzt als
-- gewoehnlicher Dateianhang beim Kunden, damit es in dessen Akte neben allen
-- anderen Unterlagen steht - der Verweis erspart die Suche danach.
ALTER TABLE "Spielauftrag" ADD COLUMN "dateianhangId" INTEGER;
ALTER TABLE "Rechnung" ADD COLUMN "dateianhangId" INTEGER;

ALTER TABLE "Spielauftrag" ADD CONSTRAINT "Spielauftrag_dateianhangId_fkey"
  FOREIGN KEY ("dateianhangId") REFERENCES "Dateianhang"("id") ON DELETE SET NULL ON UPDATE CASCADE;
ALTER TABLE "Rechnung" ADD CONSTRAINT "Rechnung_dateianhangId_fkey"
  FOREIGN KEY ("dateianhangId") REFERENCES "Dateianhang"("id") ON DELETE SET NULL ON UPDATE CASCADE;

-- Bestandsdokumente nachziehen: bisher hingen sie an den eigenen Entitaetstypen
-- "Spielauftrag"/"Rechnung" und waren dadurch in keiner Kundenakte sichtbar.
-- Gab es mehrere Ablagen zu einem Vorgang, gewinnt die juengste - genau die hat
-- der Versand bisher auch verschickt (ladePdf: orderBy id desc).
UPDATE "Spielauftrag" s SET "dateianhangId" = (
  SELECT MAX(d."id") FROM "Dateianhang" d
  WHERE d."entityType" = 'Spielauftrag' AND d."entityId" = s."id"
);
UPDATE "Rechnung" r SET "dateianhangId" = (
  SELECT MAX(d."id") FROM "Dateianhang" d
  WHERE d."entityType" = 'Rechnung' AND d."entityId" = r."id"
);

UPDATE "Dateianhang" d SET "entityType" = 'Kunde', "entityId" = t."kundeId"
  FROM "Spielauftrag" s JOIN "Termin" t ON t."id" = s."terminId"
  WHERE d."entityType" = 'Spielauftrag' AND d."entityId" = s."id" AND t."kundeId" IS NOT NULL;
UPDATE "Dateianhang" d SET "entityType" = 'Kunde', "entityId" = t."kundeId"
  FROM "Rechnung" r JOIN "Termin" t ON t."id" = r."terminId"
  WHERE d."entityType" = 'Rechnung' AND d."entityId" = r."id" AND t."kundeId" IS NOT NULL;

-- Ohne Kunden bliebe ein verwaister Verweis stehen; solche Dokumente werden zu
-- freien Dateien, die der Dateibrowser weiterhin auflistet.
UPDATE "Dateianhang" SET "entityType" = NULL, "entityId" = NULL
  WHERE "entityType" IN ('Spielauftrag', 'Rechnung');
