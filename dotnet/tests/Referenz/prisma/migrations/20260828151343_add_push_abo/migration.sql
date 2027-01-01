-- Geraete, die Push-Meldungen empfangen wollen. Ein Benutzer kann mehrere haben
-- (Telefon, Tablet, Rechner), deshalb haengt das Abo am Geraet.
CREATE TABLE "PushAbo" (
    "id" SERIAL NOT NULL,
    "userId" INTEGER NOT NULL,
    "endpoint" TEXT NOT NULL,
    "p256dh" TEXT NOT NULL,
    "auth" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "PushAbo_pkey" PRIMARY KEY ("id")
);

CREATE UNIQUE INDEX "PushAbo_endpoint_key" ON "PushAbo"("endpoint");
CREATE INDEX "PushAbo_userId_idx" ON "PushAbo"("userId");

-- Beim Loeschen eines Kontos verschwinden auch seine Geraete-Abos: Sie haetten
-- ohne Konto keine Bedeutung mehr und wuerden ins Leere zustellen.
ALTER TABLE "PushAbo" ADD CONSTRAINT "PushAbo_userId_fkey"
    FOREIGN KEY ("userId") REFERENCES "User"("id") ON DELETE CASCADE ON UPDATE CASCADE;
