ALTER TABLE "AspNetUsers"
    ADD COLUMN IF NOT EXISTS "Name" character varying(100),
    ADD COLUMN IF NOT EXISTS "DateOfBirth" timestamp with time zone;
