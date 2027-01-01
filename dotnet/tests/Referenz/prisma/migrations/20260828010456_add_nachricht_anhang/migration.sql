-- Optionaler Textanhang an der Nachricht (heute: Kalendereintrag im ICS-Format).
-- Als fertiger Inhalt und nicht als Termin-Verweis, damit die Zustellschicht nur
-- anhaengt, was dasteht, und nichts von Terminen wissen muss.
ALTER TABLE "Nachricht" ADD COLUMN "anhangDateiname" TEXT;
ALTER TABLE "Nachricht" ADD COLUMN "anhangInhalt" TEXT;
ALTER TABLE "Nachricht" ADD COLUMN "anhangMimeType" TEXT;
