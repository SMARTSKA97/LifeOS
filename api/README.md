# LifeOS — Identity & Hub API

> ASP.NET Core (.NET 10) Identity Provider, OpenIddict 7 OIDC server, and LifeOS Hub API — built with Clean Architecture (`Domain` / `Application` / `Infrastructure` / `Presentation`).

## Project Structure

```text
src/
├── Domain/           # Pure C# entities, Result<T>, validation rules, catalog & hub models
├── Application/      # Use cases (Auth, 2FA, Sessions, Passcode Lock, AppConfig Vault, Feedback, Blog)
├── Infrastructure/   # EF Core (PostgreSQL), Data Protection key ring, Redis/Memory OTP, Brevo Email
└── Presentation/     # Minimal API endpoints, OpenIddict endpoints, Antiforgery, Rate Limiting
tests/
└── LifeOS.Identity.Tests/
```

## Key Endpoints

| Group | Endpoints | Description |
| --- | --- | --- |
| **OIDC** | `/.well-known/openid-configuration`, `/connect/authorize`, `/connect/token`, `/connect/userinfo`, `/connect/logout` | OpenIddict 7 Authorization Code + S256 PKCE |
| **Auth** | `POST /login`, `POST /login/2fa`, `GET /api/auth/session`, `POST /api/auth/logout` | Cookie session sign-in, TOTP/recovery 2FA, sign-out |
| **Registration & Recovery** | `POST /api/auth/register`, `/verify-registration`, `/forgot-password`, `/verify-otp`, `/reset-password` | 6-digit HMAC-SHA256 email OTP flows |
| **Security & Sessions** | `GET /api/sessions`, `POST /api/sessions/{id}/revoke`, `POST /api/session/lock`, `/unlock`, `/api/settings/2fa/*`, `PUT /api/settings/passcode` | Device management, back-channel logout, TOTP 2FA, `423 Locked` screen lock |
| **App Vault** | `GET\|PUT\|DELETE /api/settings/apps/{appId}`, `GET /api/internal/app-config/{appId}/{subject}` | Encrypted per-app user credentials (e.g. HealthOS `Intervals.icu`) |
| **Feedback & Blog** | `GET\|POST /api/feedback`, `GET /api/blog/published`, `POST /api/blog/comments`, `POST /api/blog/admin/upsert` | Multi-app feedback hub & DB-stored blog/changelog |
| **Admin** | `POST /api/admin/bootstrap`, `POST /api/admin/promote`, `GET /api/admin/users` | First-admin bootstrap (`LifeOS:AdminBootstrapKey`) & role management |
