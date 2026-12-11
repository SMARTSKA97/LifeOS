# LifeOS

LifeOS is a unified personal operating system designed to bring every area of life improvement—finance, health, habits, and beyond—into one calm workspace. Each domain application is **independently deployed** with its own database and release cycle, while **LifeOS SSO** connects them seamlessly behind a single account.

- **Finplanner** *(Live)* — Personal finance, real available cash, credit cards, EMIs, budgets, and shared splits.
- **HealthOS** *(Coming Soon)* — Training, recovery, sleep, and wellness with Integrations like Intervals.icu.
- **Focus, Habits & Uniform Feedback Hub** — Modular life pillars and one shared feedback/changelog hub across all apps.

---

## Repository Structure

| Directory | Purpose |
| --- | --- |
| `api/` | .NET 10 Clean Architecture IdP & Hub API (`Domain`, `Application`, `Infrastructure`, `Presentation`, `tests`) — see [api/README.md](api/README.md) |
| `ui/` | Angular 20 (zoneless, standalone, `OnPush`) portal, auth, settings vault, feedback hub, blog, and admin console — see [ui/README.md](ui/README.md) |
| `db/` | PostgreSQL bootstrap (`init.sql`) and versioned Flyway SQL migrations (`V1`–`V7`) |
| `.github/` | GitHub Actions CI/CD workflow (`ci-cd.yml`) and Dependabot config |
| `compose.yaml` | Local PostgreSQL 16, Redis 7, and Flyway migration services |

---

## Getting Started

### 1. Start Databases & Run Migrations

```powershell
docker compose up -d --wait postgres redis
docker compose run --rm migrate-identity
```

### 2. Run the API (`http://127.0.0.1:5151/`)

```powershell
cd .\api
dotnet run --project .\src\Presentation\LifeOS.Identity.csproj
```

All settings—including `IssuerUri`, `PortalUrl`, `Apps` (OIDC clients & allowed config keys), `RateLimiting`, `DemoUser`, `AdminBootstrapKey`, and `Brevo`—are configured via `appsettings.json` / `appsettings.Development.json` or environment variables.

### 3. Build or Run the Angular UI

```powershell
cd .\ui
npm ci
npm run build
```

### 4. Bootstrap First Admin

Sign in to your account, set `LifeOS__AdminBootstrapKey` in configuration, open `/admin`, and enter the key (works only while no Admin exists). From `/admin` you can publish DB-backed blog posts, triage Feedback Hub items, and promote other Admins.

---

## Verification

```powershell
dotnet test .\api\tests\LifeOS.Identity.Tests\LifeOS.Identity.Tests.csproj
npm --prefix .\ui run typecheck
npm --prefix .\ui run build
```
