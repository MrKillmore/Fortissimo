-- Wann und an welche Adresse Spielauftrag bzw. Rechnung an den Kunden gingen.
-- Am Vorgang und nicht im Nachrichten-Protokoll: Kunden sind dort keine
-- Empfaenger, und hier schaut man ohnehin hin, wenn man den Stand wissen will.
ALTER TABLE "Spielauftrag" ADD COLUMN "versendetAm" TIMESTAMP(3);
ALTER TABLE "Spielauftrag" ADD COLUMN "versendetAn" TEXT;
ALTER TABLE "Rechnung" ADD COLUMN "versendetAm" TIMESTAMP(3);
ALTER TABLE "Rechnung" ADD COLUMN "versendetAn" TEXT;
