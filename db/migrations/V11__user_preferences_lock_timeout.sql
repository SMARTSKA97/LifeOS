ALTER TABLE "UserPreferences"
    ADD COLUMN IF NOT EXISTS "LockTimeoutMinutes" integer NOT NULL DEFAULT 15;
