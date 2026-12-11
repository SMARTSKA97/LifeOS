# LifeOS — Angular Portal & Hub UI

> Standalone, zoneless Angular 20 frontend for the LifeOS hub, public portal, authentication flows, settings vault, feedback hub, DB-backed blog, and admin console.

## Scripts

```bash
npm ci
npm start        # Live-reload dev server on http://localhost:4300
npm run typecheck
npm run build    # Production bundle -> dist/lifeos
```

## Routes

- **Public**: `/`, `/features`, `/security`, `/roadmap`, `/insights`, `/about`, `/blog`, `/blog/:slug`
- **Auth**: `/login` (with 2FA step), `/register` (4-step email OTP), `/forgot-password`, `/reset-password`
- **Hub**: `/apps`, `/settings` (Preferences, 2FA, Passcode Lock, Devices, HealthOS Vault), `/feedback`, `/admin`
