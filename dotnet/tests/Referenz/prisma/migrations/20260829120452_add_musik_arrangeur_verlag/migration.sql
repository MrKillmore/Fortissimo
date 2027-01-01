-- Arrangeur: wer das Stueck fuer den Verein bearbeitet hat (bei Blasmusik oft
-- wichtiger als der Originalkomponist). Verlag: fuer Nachbestellung und
-- Rechteklaerung. Beide kommen aus dem Altsystem (T_MUSIKSTUECKE).
ALTER TABLE "Musikstueck" ADD COLUMN "arrangeur" TEXT;
ALTER TABLE "Musikstueck" ADD COLUMN "verlag" TEXT;
