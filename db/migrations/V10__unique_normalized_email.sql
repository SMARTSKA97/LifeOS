DROP INDEX IF EXISTS "EmailIndex";
CREATE UNIQUE INDEX IF NOT EXISTS "EmailIndex"
    ON "AspNetUsers" ("NormalizedEmail")
    WHERE "NormalizedEmail" IS NOT NULL;
