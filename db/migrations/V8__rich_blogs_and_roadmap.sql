ALTER TABLE "FeedbackItems"
    ADD COLUMN IF NOT EXISTS "TargetRelease" character varying(64);

CREATE TABLE IF NOT EXISTS "RoadmapMilestones" (
    "Id" text NOT NULL,
    "ReleaseKey" character varying(64) NOT NULL,
    "Title" character varying(160) NOT NULL,
    "Timeframe" character varying(64) NOT NULL,
    "AppId" character varying(64) NOT NULL DEFAULT 'lifeos',
    "Summary" text NOT NULL,
    "Status" character varying(32) NOT NULL DEFAULT 'Planned',
    "SortOrder" integer NOT NULL DEFAULT 0,
    "UpdatedUtc" timestamp with time zone NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_RoadmapMilestones" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_RoadmapMilestones_ReleaseKey"
    ON "RoadmapMilestones" ("ReleaseKey");

INSERT INTO "RoadmapMilestones" ("Id", "ReleaseKey", "Title", "Timeframe", "AppId", "Summary", "Status", "SortOrder", "UpdatedUtc")
VALUES
(
    'ms-finplanner-sso',
    'v1-finplanner-sso',
    'Finplanner & Central SSO Foundation',
    'Now · Live',
    'finplanner',
    'Single sign-on via OpenIddict 7 (S256 PKCE), 4-step email OTP registration, password recovery, and Finplanner connected.',
    'Shipped',
    1,
    NOW()
),
(
    'ms-hub-security',
    'v1-1-hub-vault',
    'Hub Security, 2FA & HealthOS Vault',
    'Now · Live',
    'lifeos',
    'TOTP 2FA with recovery codes, server-enforced 423 Locked screen passcode, device management, and encrypted per-app settings vault.',
    'Shipped',
    2,
    NOW()
),
(
    'ms-healthos',
    'v2-healthos',
    'HealthOS & Intervals.icu Launch',
    'Next · Q1 2027',
    'healthos',
    'Dedicated HealthOS deployment for workouts, recovery, sleep, and Intervals.icu sync powered by your LifeOS Vault credentials.',
    'In Progress',
    3,
    NOW()
),
(
    'ms-habits-crosslife',
    'v3-habits-insights',
    'Habits, Focus & Cross-Life Insights',
    'Future · 2027',
    'lifeos',
    'Daily rituals, focus blocks, and opt-in cross-app insights connecting financial wellness, training load, and personal habits.',
    'Planned',
    4,
    NOW()
)
ON CONFLICT ("ReleaseKey") DO NOTHING;

UPDATE "BlogPosts"
SET
    "Excerpt" = 'How keeping Finplanner, HealthOS, and future life pillars independently deployed behind one subdomain-isolated SSO hub avoids monolith bloat.',
    "ContentMarkdown" =
        '## The Monolith Trap in Personal Software' || E'\n\n' ||
        'When building a personal operating system that spans finance, physical training, habits, and reflection, it is tempting to put everything into a single database and a single backend. That works for the first month—and then every release becomes risky, schemas tangle, and a bug in one module can take down your entire workspace.' || E'\n\n' ||
        '### Why Subdomains + Independent Deployments Win' || E'\n\n' ||
        'LifeOS takes a deliberately modular approach: **finplanner.ska97.com**, **health.ska97.com**, and **lifeos.ska97.com** each run as independent deployments with their own PostgreSQL schemas and release cadences.' || E'\n\n' ||
        '- **Zero reverse-proxy coupling**: Each app deploys directly to its own host with a standard DNS CNAME—no fragile path rewriting or shared base-href hacks.' || E'\n' ||
        '- **Strict browser origin isolation**: Browsers isolate HostOnly cookies, localStorage, Service Workers, and Content Security Policy per subdomain.' || E'\n' ||
        '- **Immutable subject mapping**: Connected apps never store your password or duplicate profile tables; they only map your immutable LifeOS `sub` claim to domain records like transactions or workouts.' || E'\n\n' ||
        '### How Seamless SSO Bridges Them' || E'\n\n' ||
        'OpenIddict 7 powers Authorization Code flow with mandatory `S256` PKCE. When you click **Open Finplanner** from `/apps`, Finplanner’s backend exchanges the 2-minute authorization code server-side and issues an `HttpOnly` session cookie—zero OAuth tokens ever touch browser JavaScript.',
    "UpdatedUtc" = NOW()
WHERE "Slug" = 'introducing-lifeos-unified-hub';

UPDATE "BlogPosts"
SET
    "Excerpt" = 'Why client-side lock overlays are trivial to bypass in DevTools—and how LifeOS enforces 423 Locked, TOTP 2FA, and Back-Channel Logout at the API boundary.',
    "ContentMarkdown" =
        '## The Illusion of Client-Side Lock Screens' || E'\n\n' ||
        'Many web apps implement a quick PIN lock by rendering a fullscreen modal in Angular or React. The problem? Any user (or script) can open DevTools, delete the overlay DOM node, or read cached JSON directly from memory—and the underlying `HttpOnly` session cookie remains completely valid.' || E'\n\n' ||
        '### Server-Enforced 423 Locked' || E'\n\n' ||
        'In LifeOS, locking your screen calls `POST /api/session/lock`, which flips `IsLocked = true` on your active `UserSessions` record in PostgreSQL. From that millisecond onward:' || E'\n\n' ||
        '- Every protected LifeOS endpoint rejects requests with HTTP `423 Locked`.' || E'\n' ||
        '- The Angular shell clears sensitive in-memory signals and renders `LockScreenComponent`.' || E'\n' ||
        '- Unlocking requires verifying your PBKDF2-hashed 6-digit passcode via `POST /api/session/unlock` (rate-limited).' || E'\n\n' ||
        '### TOTP 2FA & Coordinated Back-Channel Logout' || E'\n\n' ||
        'For sign-in protection, LifeOS integrates ASP.NET Core Identity TOTP authenticator apps with 10 one-time recovery codes. And when you revoke a device from `/settings`, LifeOS records an outbox event and dispatches HMAC-SHA256 signed back-channel logout notifications to every connected app.',
    "UpdatedUtc" = NOW()
WHERE "Slug" = 'server-enforced-screen-lock-and-2fa';

INSERT INTO "BlogPosts" ("Id", "Title", "Slug", "Tag", "Excerpt", "ContentMarkdown", "IsPublished", "PublishedAt", "CreatedUtc", "UpdatedUtc")
VALUES
(
    'post-vault-and-feedback',
    'Encrypted Per-App Vaults & Uniform Feedback: Powering HealthOS',
    'encrypted-app-vault-and-uniform-feedback',
    'HealthOS',
    'How LifeOS stores your Intervals.icu API key encrypted at rest for HealthOS and unifies feature requests into a live self-adjusting roadmap.',
    '## Detaching Credentials Without Duplicating Users' || E'\n\n' ||
    'HealthOS needs your **Intervals.icu** Athlete ID and API key to sync training load, HRV, and recovery metrics. Storing those credentials inside LifeOS instead of duplicating user-settings tables in every app keeps your account clean and centralized.' || E'\n\n' ||
    '### Envelope Encryption with PostgreSQL Key Ring' || E'\n\n' ||
    '- In `/settings`, you enter your Intervals.icu API key once. LifeOS protects it with ASP.NET Core `IDataProtector` (`LifeOS.AppConfig.v1`) backed by a persistent PostgreSQL Data Protection key ring.' || E'\n' ||
    '- Browser UIs only ever receive masked previews (e.g. `••••••••7654`).' || E'\n' ||
    '- HealthOS’s backend retrieves decrypted credentials server-to-server via `/api/internal/app-config/healthos/{subject}` using its confidential client credentials.' || E'\n\n' ||
    '### From Feedback Hub Straight to the Live Roadmap' || E'\n\n' ||
    'Every feature request submitted in `/feedback` carries an `AppId` (`lifeos`, `finplanner`, or `healthos`). When an Admin marks a request as **Under Process**, **Planned**, **In Progress**, or **Shipped**, the `/roadmap` timeline automatically places it under the matching release milestone—keeping the community in sync with zero manual edits.',
    TRUE,
    NOW(),
    NOW(),
    NOW()
)
ON CONFLICT ("Slug") DO NOTHING;
