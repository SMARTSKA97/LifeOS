CREATE TABLE IF NOT EXISTS "DataProtectionKeys" (
    "Id" text NOT NULL,
    "FriendlyName" text NOT NULL,
    "Xml" text NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_DataProtectionKeys" PRIMARY KEY ("Id")
);
