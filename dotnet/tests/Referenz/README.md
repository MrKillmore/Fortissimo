# Historische Referenz: das Prisma-Schema

Hier liegt das Datenbankschema, wie es die abgelöste TypeScript-Fassung
geführt hat (`backend/prisma/` bis v1.3.0): `schema.prisma` und die 29
Migrationen, in denen das heutige Schema entstanden ist.

Es liegt nicht aus Nostalgie hier, sondern weil zwei Dinge daran hängen:

- **Der Konvertierungsnachweis.** `SchemaAequivalenzTests` baut aus diesen
  Migrationen eine Datenbank auf, migriert eine zweite bis zur
  EF-Initialmigration und vergleicht Spalten, Bedingungen und Indizes. Das
  ist ein einmaliger Beweis, keine laufende Invariante: Spätere
  EF-Migrationen entwickeln das Schema absichtlich weiter und lassen den
  Test unberührt.
- **Der Baseline-Pfad.** `DatenbankStart` muss eine Bestandsdatenbank
  erkennen, die ursprünglich von Prisma angelegt wurde (`_prisma_migrations`
  ohne `__EFMigrationsHistory`) und die EF-Initialmigration dort nur
  eintragen statt ausführen. Jede Installation von vor v2.0.0 ist eine
  solche Datenbank — die produktive eingeschlossen. Getestet wird das gegen
  eine Datenbank, die aus genau diesen Migrationen entsteht.

Die Dateien werden **nicht** gepflegt. Neue Schemaänderungen laufen
ausschließlich über EF-Migrationen unter
`dotnet/src/Fortissimo.Data/Migrations/`.
