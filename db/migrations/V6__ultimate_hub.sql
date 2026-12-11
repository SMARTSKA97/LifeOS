CREATE TABLE IF NOT EXISTS "UserSessions" (
    "Id" text NOT NULL,
    "UserId" text NOT NULL,
    "Device" character varying(200) NOT NULL,
    "IpAddress" character varying(64) NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    "LastActiveUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    "IsLocked" boolean NOT NULL DEFAULT FALSE,
    "RevokedUtc" timestamp with time zone,
    CONSTRAINT "PK_UserSessions" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_UserSessions_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS "IX_UserSessions_UserId_RevokedUtc"
    ON "UserSessions" ("UserId", "RevokedUtc");

CREATE TABLE IF NOT EXISTS "UserPasscodes" (
    "UserId" text NOT NULL,
    "PasscodeHash" text NOT NULL,
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_UserPasscodes" PRIMARY KEY ("UserId"),
    CONSTRAINT "FK_UserPasscodes_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "FeedbackItems" (
    "Id" text NOT NULL,
    "AppId" character varying(64) NOT NULL,
    "UserId" text NOT NULL,
    "AuthorName" character varying(100) NOT NULL,
    "Title" character varying(160) NOT NULL,
    "Description" text NOT NULL,
    "Category" character varying(32) NOT NULL DEFAULT 'Feature',
    "Status" character varying(32) NOT NULL DEFAULT 'Open',
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_FeedbackItems" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_FeedbackItems_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS "IX_FeedbackItems_AppId_Status"
    ON "FeedbackItems" ("AppId", "Status");

CREATE TABLE IF NOT EXISTS "FeedbackComments" (
    "Id" text NOT NULL,
    "FeedbackItemId" text NOT NULL,
    "UserId" text NOT NULL,
    "AuthorName" character varying(100) NOT NULL,
    "Body" text NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_FeedbackComments" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_FeedbackComments_FeedbackItems_FeedbackItemId" FOREIGN KEY ("FeedbackItemId") REFERENCES "FeedbackItems" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_FeedbackComments_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "FeedbackVotes" (
    "FeedbackItemId" text NOT NULL,
    "UserId" text NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_FeedbackVotes" PRIMARY KEY ("FeedbackItemId", "UserId"),
    CONSTRAINT "FK_FeedbackVotes_FeedbackItems_FeedbackItemId" FOREIGN KEY ("FeedbackItemId") REFERENCES "FeedbackItems" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_FeedbackVotes_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "OutboxEvents" (
    "Id" text NOT NULL,
    "EventType" character varying(100) NOT NULL,
    "AppId" character varying(64) NOT NULL,
    "PayloadJson" text NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    "DeliveredUtc" timestamp with time zone,
    CONSTRAINT "PK_OutboxEvents" PRIMARY KEY ("Id")
);
