CREATE TABLE IF NOT EXISTS "BlogPosts" (
    "Id" text NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Slug" character varying(200) NOT NULL,
    "Tag" character varying(64) NOT NULL DEFAULT 'Platform',
    "Excerpt" character varying(500) NOT NULL DEFAULT '',
    "ContentMarkdown" text NOT NULL,
    "IsPublished" boolean NOT NULL DEFAULT FALSE,
    "PublishedAt" timestamp with time zone,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_BlogPosts" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_BlogPosts_Slug"
    ON "BlogPosts" ("Slug");

CREATE TABLE IF NOT EXISTS "BlogPostComments" (
    "Id" text NOT NULL,
    "BlogPostId" text NOT NULL,
    "UserId" text NOT NULL,
    "AuthorName" character varying(100) NOT NULL,
    "Body" text NOT NULL,
    "CreatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_BlogPostComments" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_BlogPostComments_BlogPosts_BlogPostId" FOREIGN KEY ("BlogPostId") REFERENCES "BlogPosts" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_BlogPostComments_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

INSERT INTO "BlogPosts" ("Id", "Title", "Slug", "Tag", "Excerpt", "ContentMarkdown", "IsPublished", "PublishedAt", "CreatedUtc", "UpdatedUtc")
VALUES
(
    'post-lifeos-hub',
    'Why LifeOS separates identity from domain apps',
    'introducing-lifeos-unified-hub',
    'Platform',
    'How keeping Finplanner, HealthOS, and future life pillars independently deployed behind one SSO hub avoids monolith bloat.',
    'Personal finance and physical training have very different data models and release cadences. By keeping Finplanner and HealthOS as separate deployments, each app stays fast and focused while sharing one LifeOS sign-in.' || E'\n\n' ||
    'LifeOS owns your profile, credentials, 2FA, and encrypted per-app settings (such as your HealthOS Intervals.icu API key). Connected apps only store your immutable subject ID alongside your domain records.',
    TRUE,
    NOW(),
    NOW(),
    NOW()
),
(
    'post-lock-and-2fa',
    'Designing an unbypassable browser screen-lock passcode',
    'server-enforced-screen-lock-and-2fa',
    'Trust & SSO',
    'Why client-side lock overlays are easy to bypass—and how LifeOS enforces 423 Locked at the API boundary.',
    'When you lock your LifeOS session, the browser clears in-memory state and tells the server to mark your SessionId as locked. Every protected endpoint returns 423 Locked until you verify your 6-digit passcode.' || E'\n\n' ||
    'Alongside authenticator app TOTP 2FA and 10 recovery codes, revoking a device in LifeOS dispatches signed back-channel logout notifications to connected apps.',
    TRUE,
    NOW(),
    NOW(),
    NOW()
)
ON CONFLICT ("Slug") DO NOTHING;
