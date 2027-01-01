-- Uniformgroessen fuer Sammelbestellungen. Als Verweis auf Stammdaten und nicht
-- als Freitext, damit sich zaehlen laesst, wie viele Stueck je Groesse gebraucht
-- werden - bei Freitext staenden "52", "52 " und "Gr. 52" nebeneinander.
ALTER TABLE "Mitglied" ADD COLUMN "jackengroesseId" INTEGER;
ALTER TABLE "Mitglied" ADD COLUMN "hosengroesseId" INTEGER;

ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_jackengroesseId_fkey"
    FOREIGN KEY ("jackengroesseId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;
ALTER TABLE "Mitglied" ADD CONSTRAINT "Mitglied_hosengroesseId_fkey"
    FOREIGN KEY ("hosengroesseId") REFERENCES "StammdatenWert"("id") ON DELETE SET NULL ON UPDATE CASCADE;
