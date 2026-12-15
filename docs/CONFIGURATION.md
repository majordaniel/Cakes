# Local configuration

The local stack uses development-only values. Never use the sample passwords, signing keys, or payment credentials outside a local development environment. Real secrets belong in user-secrets, environment variables, or a secret vault; do not commit them.

## Start SQL Server and the API

Copy `.env.example` to `.env` and change its local-only values if needed. Then run:

```sh
docker compose up -d db api mailpit azurite
```

Compose reads the database password and port values from `.env`. The API container uses the `DockerConnection` and `HangfireConnection` values with SQL Server host `db`. It applies EF Core migrations on startup in Development. The API listens on port 5080 from the host; Swagger is at `http://localhost:5080/swagger` and the database health endpoint is `http://localhost:5080/health/ready`.

For a host-run API, select `DefaultConnection`, which uses `localhost,1433`. Put the SQL password in an environment override or user-secrets. `scripts/db-update.sh` and `scripts/db-update.ps1` read `SQL_SA_PASSWORD` from `.env` (if present) and apply migrations manually. The EF command-line tool (`dotnet-ef`) must be installed.

## Settings

`src/CakeShop.Api/appsettings.json` shows non-development placeholders. `appsettings.Development.json` contains local development values. Environment variables override both JSON files using the standard double-underscore form, for example `ConnectionStrings__DefaultConnection` or `Jwt__SigningKey`.

| Section and key | Purpose / local value |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | Host-run SQL Server connection (`localhost,1433`). |
| `ConnectionStrings:DockerConnection` | API-container SQL Server connection (`db,1433`). |
| `ConnectionStrings:HangfireConnection` | Hangfire SQL storage connection to the same `CakeShop` database. |
| `Database:ConnectionStringName` | Selects the application connection string; `DefaultConnection` locally, `DockerConnection` in the API container. |
| `Jwt:Issuer`, `Jwt:Audience` | Token issuer and audience, both `CakeShop` locally. |
| `Jwt:SigningKey` | Development-only signing key (32 bytes minimum); override outside Development. |
| `Jwt:AccessTokenMinutes`, `Jwt:RefreshTokenDays` | Documented token lifetime settings. |
| `Tenancy:MasterDomain` | Local platform host, `localhost`. |
| `Tenancy:DevDomainSuffix` | Local tenant host suffix, `.localhost`. |
| `Tenancy:InternalApiKey` | Development-only key for trusted forwarded tenant-host requests. Compose maps `INTERNAL_API_KEY` here. |
| `Tenancy:HostCacheSeconds` | Tenant-host lookup cache duration. |
| `Cors:AllowedOrigins` | Local web origins: `http://localhost:3000` and `http://*.localhost:3000`. |
| `Urls` | Host API URL `http://localhost:5080`; Compose overrides the container listener to port 8080. |
| `Swagger:Enabled` | Disabled in base settings and enabled in Development. |
| `FileStorage:Provider`, `FileStorage:LocalPath`, `FileStorage:PublicBaseUrl` | Local disk upload provider, storage directory, and public URL. |
| `Payments:UseFakeGateway` | Development fake-gateway flag. Provider credentials are supplied only through environment variables. |
| `Payments:AttemptMinutes`, `Payments:CallbackUrl` | Payment-attempt expiry and local checkout callback. |
| `Payments:Paystack:SecretKey`, `Payments:Flutterwave:SecretKey`, `Payments:Flutterwave:WebhookHash` | Placeholders in JSON; real values are environment-only (`PAYSTACK_SECRET_KEY`, `FLUTTERWAVE_SECRET_KEY`, `FLUTTERWAVE_WEBHOOK_HASH`). |
| `Email:FromAddress`, `Email:FromName` | Local email sender identity. |
| `Email:Smtp:Host`, `Email:Smtp:Port` | SMTP endpoint; `mailpit:1025` in Compose and `localhost:1025` for a host-run API. |
| `Email:Smtp:EnableSsl`, `Email:Smtp:Username`, `Email:Smtp:Password` | SMTP transport options; authentication is empty for local Mailpit. |
| `Notifications:Provider` | Email provider selector (`Smtp` locally; optional `SendGrid`). |
| `Notifications:SendGrid:ApiKey` | Placeholder; provide a real key only through an environment secret. |
| `Notifications:Sms:Enabled`, `Notifications:WhatsApp:Enabled` | Provider feature toggles; both disabled locally. |
| `Hangfire:DashboardEnabled`, `Hangfire:DashboardPath`, `Hangfire:WorkerCount` | Restricted Hangfire dashboard path/toggle and background worker count. Development enables `/hangfire`; access requires platform-admin, `jobs.view`, or `notifications.manage`. |
| `AutoCloseAfterHours` | Tenant setting controlling automatic completion of delivered/collected orders without an open issue; default is 48 hours. |
| `Notifications:BirthdayReminderDays` | Tenant setting for birthday reminder timing; default is 7 days before the birthday. |
| `Notifications:AbandonedCartRemindersEnabled`, `Notifications:AbandonedCartReminderAfterHours` | Tenant settings controlling optional abandoned-cart reminders and their age threshold; disabled by default and 24 hours when enabled. |
| `Serilog:MinimumLevel`, `Serilog:WriteTo`, `Serilog:Enrich` | Structured logging level, console sink, and log-context enrichment. |
| `Seeding:Enabled`, `Seeding:ResetOnStart`, `Seeding:TestPassword` | Development-only, idempotent seed toggle, no-reset default, and local test password. Compose maps `SEEDING_TEST_PASSWORD` to this setting (default `Test@12345!`); `DemoData:Password` remains separate for legacy demo accounts. Seed calls are skipped unless the environment is Development and this flag is true. |
| `BootstrapPlatformAdmin:Email`, `BootstrapPlatformAdmin:Password` | Optional local platform-admin bootstrap credentials. |
| `DemoData:Password` | Password for the existing local demo seed. |
| `Features:Wallet`, `Features:Sms`, `Features:WhatsApp`, `Features:GuestCheckout` | Local feature defaults. |
| `Availability:ReservationMinutes` | Local soft-reservation timeout. |
| `CustomerAuth:ExposeOtpInDevelopment` | Exposes test OTPs only in Development. |
| `StaffAuthRateLimit:PermitLimit`, `StaffAuthRateLimit:WindowMinutes` | Fixed-window staff login limits. Production defaults to 10 attempts per 5 minutes; Development allows 100 attempts per 5 minutes so the seeded roles can be verified together. |
| Platform security | Platform users, impersonation sessions and audit logs are stored in `PlatformUserInvites`, `ImpersonationSessions` and append-only `AuditLogs`. Super Admin manages platform users; Platform Support is read-mostly and can start time-boxed tenant-admin impersonation. |
| Plans and feature flags | Development seeding creates Basic and Pro plans plus platform flags. Effective values resolve as default → plan → tenant override and are cached per tenant. Plan limits cover branches, staff users and products; the platform console manages them at `/platform/plans` and `/platform/feature-flags`. |
| `Storefront:BaseUrl` | Local customer-facing web origin. |

## `.env.example` values

- `SQL_SA_PASSWORD` is the local SQL Server SA password used by Compose and the manual migration scripts.
- `INTERNAL_API_KEY` and `JWT_SIGNING_KEY` are local examples only.
- `SEEDING_TEST_PASSWORD` configures the section 7 named test users; it must match `TESTCREDENTIALS.md`.
- `API_PORT`, `MAILPIT_*`, and `AZURITE_*` set host ports for the local services.
- Payment, SMTP, and SendGrid keys are blank or local defaults; never add production credentials to `.env.example`.

Compose services and their local endpoints:

| Service | Endpoint |
| --- | --- |
| API / Swagger | `http://localhost:5080` / `http://localhost:5080/swagger` |
| SQL Server | `localhost,1433` |
| Mailpit SMTP / web UI | `localhost:1025` / `http://localhost:8025` |
| Azurite Blob / Queue / Table | `localhost:10000` / `localhost:10001` / `localhost:10002` |
