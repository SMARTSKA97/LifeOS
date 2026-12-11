# LifeOS

LifeOS is a unified personal operating system designed to bring every area of life improvement—finance, health, habits, and beyond—into one calm workspace. Each domain application is **independently deployed** with its own database and release cycle, while **LifeOS SSO** connects them seamlessly behind a single account.

- **Finplanner** *(Live)* — Personal finance, real available cash, credit cards, EMIs, budgets, and shared splits (`/finance`).
- **HealthOS** *(Coming Soon)* — Training, recovery, sleep, and wellness with Integrations like Intervals.icu.
- **Focus, Habits & Shared Feedback** *(Planned)* — Modular life pillars and unified cross-app feedback.

---

## Repository Structure

| Directory | Purpose |
| --- | --- |
| `api/src/Domain/` | Domain models (`Result`, `PendingRegistration`, `OtpPurpose`, `AccountRules`) with zero framework dependencies |
| `api/src/Application/` | Use cases (`PasswordSignIn`, `InitiateRegistration`, `CompleteRegistration`, `ForgotPassword`, `VerifyResetOtp`, `ResetPassword`, `AccountAvailability`) and gateway contracts |
| `api/src/Infrastructure/` | ASP.NET Core Identity (`ApplicationUser`), PostgreSQL/EF Core, OpenIddict 7, Redis/Memory OTP store, HMAC-SHA256 OTP hasher, and Brevo email sender |
| `api/src/Presentation/` | Minimal API endpoints, OpenIddict OIDC server, antiforgery (`X-XSRF-TOKEN`), IP-partitioned rate limiting, and security headers |
| `api/tests/LifeOS.Identity.Tests/` | xUnit tests for sign-in, OTP registration, password recovery, and redirect validation |
| `ui/` | Angular 20 (zoneless, standalone, `OnPush`) portal, public pages, `/apps` launcher, and auth flows |
| `db/` | PostgreSQL bootstrap (`init.sql`) and versioned Flyway SQL migrations (`V1`–`V3`) |
| `compose.yaml` | Local PostgreSQL 16, Redis 7, and Flyway migration services |

---

## Tech Stack

- **Backend**: .NET 10, ASP.NET Core Identity, OpenIddict 7, Entity Framework Core + Npgsql (PostgreSQL), StackExchange.Redis, xUnit
- **Frontend**: Angular 20 (zoneless change detection, signals, reactive forms, lazy-loaded routes), PrimeIcons, CSS custom properties (light/dark themes)
- **Infrastructure**: Docker Compose, PostgreSQL 16, Redis 7, Flyway 11

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js](https://nodejs.org/) (v20+) & npm
- [Docker Desktop](https://www.docker.com/) (for PostgreSQL, Redis, and Flyway)

### 1. Start Databases & Run Migrations

From the repository root:

```powershell
docker compose up -d --wait postgres redis
docker compose run --rm migrate-identity
```

### 2. Run the Identity & Auth API

```powershell
cd .\api
dotnet run --project .\src\Presentation\LifeOS.Identity.csproj
```

The API listens on `http://127.0.0.1:5151/` in standalone development mode and exposes OIDC discovery at `http://127.0.0.1:5151/.well-known/openid-configuration` and liveness at `/health`.

#### Optional Configuration

- **Redis**: Set `ConnectionStrings__Redis` (e.g. `127.0.0.1:56379,ssl=false`) to store OTP hashes and pending registrations in Redis. When omitted, LifeOS falls back to in-memory caching for local development.
- **Email (Brevo)**: Set `Brevo__ApiKey`, `Brevo__SenderName`, and `Brevo__SenderEmail` to send verification and password-reset emails via Brevo. When `Brevo:ApiKey` is not configured, email delivery is skipped with a development log entry (OTP codes are never logged).
- **OTP Secret**: Set `LifeOS__OtpSecret` to persist the HMAC-SHA256 sub-key across restarts.

### 3. Run the Angular UI

```powershell
cd .\ui
npm ci
npm start
```

Open **http://localhost:4300/** for live-reload development, or build production static assets served by the API:

```powershell
npm run build
```

---

## Verification

### Backend Tests

```powershell
dotnet test .\api\tests\LifeOS.Identity.Tests\LifeOS.Identity.Tests.csproj
```

### Frontend Typecheck & Build

```powershell
npm --prefix .\ui run typecheck
npm --prefix .\ui run build
```

---

## Security & Identity Architecture

- **OAuth 2.1 + S256 PKCE**: Confidential clients use Authorization Code flow with mandatory `S256` PKCE (`plain` disabled), exact redirect URI matching, and 2-minute authorization codes.
- **Email Verification & Password Recovery**:
  - 4-step registration (`Basic` -> `Account` -> `Security` -> `Verify`) with async email/username availability checks and 15–128 character passphrases (NIST SP 800-63B).
  - 6-digit CSPRNG OTPs hashed with keyed HMAC-SHA256, 10-minute expiration, 45s/60s resend cooldowns, and a 5-attempt lockout.
  - Password reset rotates the user's security stamp to invalidate active sessions.
- **Browser Hardening**: Antiforgery protection (`X-XSRF-TOKEN`), IP-partitioned rate limiting, `no-store` caching, strict Content Security Policy, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, and `Cross-Origin-Opener-Policy: same-origin`.

---

## Onboarding a New App

1. Register a separate confidential OpenID Connect client in OpenIddict with exact callback URLs.
2. Require Authorization Code flow with `S256` PKCE and redeem codes server-side.
3. Map the validated `iss` + `sub` claims to the app's own local user profile and database.
4. Keep app-specific roles, permissions, and third-party integration credentials inside the owning app.
