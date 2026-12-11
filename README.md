# LifeOS

LifeOS is a monorepo with a standalone Angular portal, an ASP.NET Core Identity and OpenIddict server, and versioned PostgreSQL migrations managed by Flyway. Finplanner is the first OIDC client and runs under `/finance` on the portal origin.

| Directory | Purpose |
| --- | --- |
| `identity/src/Application/` | Sign-in use case and account gateway contract, with no framework dependencies |
| `identity/src/Infrastructure/` | ASP.NET Core Identity adapter, PostgreSQL and OpenIddict stores, and local seeding |
| `identity/src/Presentation/` | HTTP endpoints, browser security policy, and dependency wiring |
| `ui/` | Angular public portal, My Apps, and sign-in |
| `db/migrations/` | Flyway SQL for the LifeOS identity database |
| `local/` | Windows launcher and browser smoke test |

The web layer calls the application use case. Infrastructure implements the application's account gateway. Identity and OpenIddict provide the account and protocol models.

## Run LifeOS with Finplanner

Use PowerShell 7.4+, Docker Compose, the .NET SDKs required by the two repositories, a patched .NET 10 runtime (10.0.16 or later), and Node.js. For the browser smoke test, install Microsoft Edge or set `LIFEOS_CHROMIUM` to a Chromium executable. This checkout expects Finplanner's API and UI client changes in sibling `api/` and `ui/` repositories. For a workspace-local runtime, pass its absolute `dotnet.exe` path as `-DotnetHost`.

```powershell
npm.cmd --prefix ./ui ci
npm.cmd --prefix ../ui ci
$env:LifeOS__DemoPassword = Read-Host 'Password for the local lifeos-demo user' -MaskInput
./local/start.ps1
```

Use a password of at least 15 characters. The first startup sets it in the local identity database. Open **http://localhost:5150/** and sign in as `lifeos-demo`. Finplanner opens at **http://localhost:5150/finance**. The combined stack's issuer uses **http://127.0.0.1:5152/**.

To use a new local account, open **My apps**, choose **Create account** on the sign-in page, and pick a username and password. Your first sign-in provisions an empty Finplanner profile against that account's immutable LifeOS subject. Local signup uses usernames. Email verification and recovery are part of the production rollout.

The launcher starts loopback-only PostgreSQL and Redis containers. Flyway applies the LifeOS migrations to `lifeos_identity` and the existing Finplanner migrations to `lifeos_finance`. The identity host seeds a local test user and a confidential OIDC client after migration. Finplanner maps that user's immutable subject to the seeded Finplanner demo user ID. API requests use a Finplanner session cookie and remain subject to Finplanner's session revocation checks. The launcher builds to `.local/stack-build/` and waits for both services to respond before reporting readiness.

Run a second PowerShell terminal from this repo to verify the complete local path.

```powershell
$env:LifeOS__DemoPassword = Read-Host 'Password for the local lifeos-demo user' -MaskInput
node ./local/smoke.mjs
```

The smoke test uses a fresh browser profile and checks sign-in, app launch, authenticated API access, CSRF rejection, and session revocation. It blocks browser requests to non-loopback hosts.

Press Ctrl+C in the launcher to stop the apps. Use `docker compose stop` to pause the databases and keep local test data. App logs are under `.local/`.

The public pages are available at `/`, `/features`, `/security`, `/roadmap`, `/insights`, and `/about`. `/apps` requires sign-in.

## Run the LifeOS UI or identity host separately

From `LifeOS/ui`, start Angular's live-reload preview:

```powershell
npm.cmd ci
npm.cmd start
```

Open **http://localhost:4300/**. The preview's My Apps and Sign in links open the combined stack on port 5150. Use `npm.cmd run build` to produce the UI served by the combined stack and the identity host's sign-in page.

From `LifeOS`, prepare the local identity database and start the backend directly:

```powershell
docker compose up -d --wait postgres
docker compose run --rm migrate-identity
cd .\identity
dotnet run --project .\src\Presentation\
```

The launch profile sets Development automatically. The direct backend publishes [OIDC discovery](http://127.0.0.1:5151/.well-known/openid-configuration) and can start against a migrated database without bootstrapping a demo user or client. Use `local/start.ps1` for an end-to-end sign-in with Finplanner. The direct backend on port 5151 can run alongside the combined issuer on port 5152.

The identity web project loads `identity/src/Presentation/appsettings.json` for common settings and `appsettings.Development.json` in the same directory for the local PostgreSQL connection. Override the connection with `ConnectionStrings__Identity` if needed. Flyway reads its database settings from `compose.yaml`.

## Run standalone Finplanner

Use the PowerShell commands below from the workspace root containing `LifeOS`, `api`, and `ui`. Standalone Finplanner uses its original sign-in and its own local database for this setup.

In the first terminal, start the local databases, apply Finplanner's migrations, and run its API.

```powershell
Set-Location .\LifeOS
docker compose up -d --wait postgres redis
@'
SELECT 'CREATE DATABASE finplanner_standalone'
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'finplanner_standalone')
\gexec
'@ | docker compose exec -T postgres psql -X -v ON_ERROR_STOP=1 -U lifeos_local -d postgres
docker compose run --rm -e FLYWAY_URL=jdbc:postgresql://postgres:5432/finplanner_standalone migrate
Set-Location ..\api
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Host=127.0.0.1;Port=55432;Database=finplanner_standalone;Username=lifeos_local;Password=lifeos-local-postgres'
$env:ConnectionStrings__Redis = '127.0.0.1:56379,ssl=false'
$env:Cors__AllowedOrigins__0 = 'http://localhost:4210'
$env:Seed__DemoUser__Enabled = 'true'
$env:Seed__DemoUser__Password = Read-Host 'Password for the local Finplanner demouser' -MaskInput
dotnet run --project .\src\Presentation\API.csproj --no-launch-profile --urls http://localhost:5018
```

In a second terminal from the workspace root, run the Finplanner Angular development server.

```powershell
Set-Location .\ui
npm.cmd ci
npm.cmd start -- --port 4210
```

Open **http://localhost:4210/** and sign in as `demouser`. Finplanner seeds the demo password on first startup. The standalone API listens at **http://localhost:5018/**.

## Database changes

Add new changes as the next versioned SQL file in `db/migrations/`. Apply them with `docker compose run --rm migrate-identity`. Finplanner publishes its own migrations from its API repository.

The local integration uses HTTP on loopback, ephemeral IdP signing keys, and a local account store. Publishing requires a production issuer and key management, account linking for existing users, and a production session and recovery rollout. HealthOS appears in the app catalog as planned. Shared feedback and centralized device management are future integrations.

## Onboard another application

Register a separate confidential OpenID Connect client for each app. Use exact callback URLs, Authorization Code with S256 PKCE, and server-side session handling. Map the validated issuer and subject to the app's local user ID. Keep each app's roles, resource authorization, and account settings in the owning app.

For production, use HTTPS with secure, host-only cookies, persistent rotated signing keys, and a protected ASP.NET Core Data Protection key ring. Apply CSRF protection to authenticated writes and verify the browser origin before accepting WebSocket connections. Test expired sessions, revoked devices, and cancelled sign-in as well as the successful flow. Plan passkeys and tested recovery before enabling production accounts. [OAuth security best current practice](https://www.rfc-editor.org/info/rfc9700/) · [OAuth for browser-based applications](https://datatracker.ietf.org/doc/rfc10017/)
