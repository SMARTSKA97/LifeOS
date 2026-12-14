CREATE TABLE IF NOT EXISTS "OnboardedApps" (
    "Id" character varying(64) NOT NULL,
    "ClientId" character varying(64) NOT NULL,
    "DisplayName" character varying(120) NOT NULL,
    "Description" text NOT NULL DEFAULT '',
    "Category" character varying(64) NOT NULL DEFAULT 'App',
    "Icon" character varying(64) NOT NULL DEFAULT 'pi-box',
    "Tone" character varying(32) NOT NULL DEFAULT 'mint',
    "Status" character varying(32) NOT NULL DEFAULT 'Available',
    "LaunchUrl" character varying(512) NOT NULL DEFAULT '/',
    "SettingsRoute" character varying(256) NULL,
    "BackChannelLogoutUri" character varying(512) NULL,
    "WebhookUrl" character varying(512) NULL,
    "RedirectUrisJson" text NOT NULL DEFAULT '[]',
    "PostLogoutRedirectUrisJson" text NOT NULL DEFAULT '[]',
    "ConfigKeysJson" text NOT NULL DEFAULT '{}',
    "IsEnabled" boolean NOT NULL DEFAULT TRUE,
    "SortOrder" integer NOT NULL DEFAULT 0,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_OnboardedApps" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_OnboardedApps_ClientId"
    ON "OnboardedApps" ("ClientId");

ALTER TABLE "RoadmapMilestones"
    ADD COLUMN IF NOT EXISTS "TargetDate" date NULL,
    ADD COLUMN IF NOT EXISTS "ShippedDate" date NULL;
