-- Ob Vereinspost zusaetzlich per E-Mail kommt. Vorbelegt mit true, damit niemand
-- durch das neue Feld stillschweigend von der Post abgeschnitten wird.
ALTER TABLE "Mitglied" ADD COLUMN "benachrichtigungPerEmail" BOOLEAN NOT NULL DEFAULT true;
