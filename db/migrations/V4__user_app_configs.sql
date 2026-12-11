CREATE TABLE IF NOT EXISTS "UserPreferences" (
    "UserId" text NOT NULL,
    "Theme" character varying(20) NOT NULL DEFAULT 'system',
    "TimeZone" character varying(64) NOT NULL DEFAULT 'UTC',
    "DefaultApp" character varying(64),
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_UserPreferences" PRIMARY KEY ("UserId"),
    CONSTRAINT "FK_UserPreferences_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "UserAppConfigs" (
    "Id" text NOT NULL,
    "UserId" text NOT NULL,
    "AppId" character varying(64) NOT NULL,
    "ConfigKey" character varying(64) NOT NULL,
    "ProtectedValue" text NOT NULL,
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_UserAppConfigs" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_UserAppConfigs_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserAppConfigs_UserId_AppId_ConfigKey"
    ON "UserAppConfigs" ("UserId", "AppId", "ConfigKey");
