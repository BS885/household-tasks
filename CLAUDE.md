# household-tasks – notes for Claude

Web system that answers "what do I do today and at what time" for a household: weekly scheduling, laundry cycles, Shabbat/holiday awareness, email reminders.

The source of truth for requirements is `docs/אפיון מערכת.md` (v1.1). Section 16 there is the development order. Read it before starting a step. This file only holds what the spec and README do not say.

## How to work with the user

The user is a junior developer who wants to learn from this project, especially the DevOps side (Docker, CI/CD, deployment, logs, monitoring).

- Before every action, say what you are about to do and how, then wait for approval. Do not batch several steps into one approval.
- Explain every line of code or config you write, in simple terms. Say why, not only what.
- Reply in Hebrew, in plain text and lists. Do not use tables in chat (the user finds them unreadable). Use English for code, comments in technical files, and commit messages. User-facing text in the app is Hebrew.
- Never run `git commit` or `git push`. The user commits herself. Suggest a commit message instead, and keep commits small and single-topic.
- Never print secrets (passwords, tokens, OAuth secrets) in chat. Secrets live in `.env` or user-secrets, never in git.
- Follow the spec's step order. Do not add features that are not in the current step.

## Architecture decisions (not obvious from the code)

- Server side has four layers, plus a worker host:
  - API: `src/HouseholdTasks.Web` (also serves the built React app from `wwwroot`). No business logic.
  - Core: `src/HouseholdTasks.Core` – entities, business rules, interfaces. Depends on nothing.
  - Service: `src/HouseholdTasks.Service` – use cases and logic. Depends only on Core.
  - Data: `src/HouseholdTasks.Data` – EF Core, database, external service implementations. Depends only on Core.
  - Worker: `src/HouseholdTasks.Worker` – background service, uses Service and Core.
- Web and Worker wire everything together with dependency injection, so Service never references Data directly. Organize code by spec module (`auth`, `tasks`, `scheduler`, `laundry`, `calendar`, `notifications`) inside each layer. Do not add a generic repository over EF Core.
- React lives in `client/` (Vite, TypeScript, Hebrew, RTL), outside `src/`. The Dockerfile builds it in its own stage and copies it into the web image.
- One Dockerfile and one image for both web and worker. The worker is started with `working_dir: /app/worker` and its own `command`. The working directory is also the ASP.NET content root, so keep it correct.
- Brevo (production email) and its DNS records belong to step 8, not step 7. Steps before that use Mailpit.
- Git: branch `main`, GitHub repo `BS885/household-tasks`.
- API style: MVC controllers in `src/HouseholdTasks.Web/Controllers` (not Minimal API), with no logic in them: they only call a Service and turn the result into HTTP. Request classes carry DataAnnotations whose messages are error codes (for example `EmailInvalid`), not texts, so React shows the Hebrew message. Unexpected exceptions become a generic 500 through one central handler, never `ex.Message` to the client.
- Sign-in is an encrypted Identity cookie (not a JWT): HttpOnly, SameSite=Lax, 14 days sliding, 401/403 instead of redirects. `Auth:SecureCookies` is true by default and false only in docker-compose and in tests. The cookie carries a `household_id` claim, read by `ClaimsCurrentHousehold`, which feeds the EF query filters. The security stamp is checked on every request, so a password reset ends old sessions at once.
- Household isolation fails closed: no household means no rows. `AllowedEmail` and `AppUser` are intentionally not filtered.
- CSRF: every POST/PUT/PATCH/DELETE on a controller needs the antiforgery token. A global filter (`AutoValidateAntiforgeryToken`, set in `Program.cs`) checks the `X-CSRF-TOKEN` header against the `HouseholdTasks.Antiforgery` cookie (HttpOnly, SameSite=Strict, Secure follows `Auth:SecureCookies`). The token comes from `GET /api/auth/csrf`. It is bound to who is signed in, so it must be fetched again after sign-in and sign-out. A request without a valid token gets 400. `AddControllersWithViews` is used on purpose: the filter needs a service that `AddControllers` does not register (there are still no Razor pages). Do not add `[IgnoreAntiforgeryToken]` to make a test pass; find out why it fails. Tests use `CreateCsrfClient()` (`tests/HouseholdTasks.Tests/CsrfHttpClient.cs`), which adds the token by itself. A test of the protection itself sets `CsrfHandler.SkipCsrf` on the request, or sends its own `X-CSRF-TOKEN` header.
- Never reveal whether an email exists or is approved: register, resend, forgot-password and every login failure answer identically. The password is validated before the approved list for the same reason.
- All emails go through `IEmailSender` (Core). The implementation uses MailKit over SMTP: Mailpit locally, Brevo in step 8. Email text lives in `Service/Auth/AccountEmails.cs`.
- Rate limits and account lockout (spec section 12) are configured in `appsettings.json` (`RateLimiting`); lockout is 5 wrong passwords then 15 minutes.
- Google sign-in (2.4ב, server side). `Microsoft.AspNetCore.Authentication.Google` 9.0.23 is pinned. The provider is registered in `AddAuth` only when `Authentication:Google:ClientId` and `ClientSecret` exist (from `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` in `.env`, through docker-compose); without them the site works and `/api/auth/google/start` redirects to `/login?google=0`. Flow: `GET /api/auth/google/start` (challenge) -> Google -> `/signin-google` (the handler, keeps the answer in Identity's temporary external cookie) -> `GET /api/auth/google/callback` -> `GoogleLogin` (Web, request-bound parts) reads the profile, `GoogleSignInService` (Service) decides, `ExternalAccountStore` (Data) links or creates, then the normal 14-day cookie is issued and the browser goes to `/`. Every failure goes to `/login?google=0` with no reason; the reason is only in the server log (`FailureReason`, never an email or token). Rules: Google must say `email_verified` (mapped to the claim `urn:google:email_verified`); the email must be on the approved list on EVERY sign-in, not only sign-up; known Google id -> sign in; an existing account with the same email -> link Google to it; otherwise create the user (no password, email confirmed) with a household named "הבית של <first name>" (or "הבית שלי"), changeable in settings. If an existing account's email was NOT confirmed, linking removes its password, so someone who registered an approved email first cannot keep access. A locked account cannot sign in through Google either. The correlation cookie is SameSite=Lax (the default None needs HTTPS). `start` and `callback` are GETs (browser navigation), so the CSRF filter does not apply; the Google handler's `state` protects them.
- EF Core, Identity and Npgsql packages are pinned (EF 9.0.23); keep the EF packages on one version. `dotnet-ef` is a local tool (`dotnet ef`): run `dotnet tool restore` once on a new machine before it works. Run it with `--project src/HouseholdTasks.Data` and no startup project (Web does not reference the design package). Review the generated SQL of each migration before applying it.

## Environment on the user's machine (Windows 11)

- `docker` is not on PATH in the Claude session. Use `C:\Users\User\AppData\Local\Programs\DockerDesktop\resources\bin\docker.exe` (or add that folder to PATH for the session).
- Docker Desktop must use the WSL 2 engine. The Docker VMM (beta) engine hung and could not start any container.
- The network is slow. A full image build takes about 14 minutes the first time. Run long builds in the background and do not start a second copy. Resetting Docker deletes local images, so a rebuild is then needed.
- Start services with `docker compose up -d --no-build` when the image already exists. Plain `up` rebuilds and re-pulls `docker/dockerfile:1`, which is slow here.
- Compose requires `POSTGRES_PASSWORD` in `.env` (see `.env.example`). `.env` is git-ignored. Postgres is intentionally not published to the host.
- Ports: web `8080`, Mailpit UI `8025`, Adminer `127.0.0.1:8081` (only with `docker compose --profile tools up -d adminer`).
- Look at the database with `docker compose exec -T postgres sh -c 'psql -U $POSTGRES_USER -d $POSTGRES_DB'` and pipe the SQL through stdin (avoids PowerShell quoting). Use `docker compose config --quiet`, never plain `config`, so the password is not printed.
- `.env` also holds `ALLOWED_EMAILS` (comma separated). On web start it is added to `allowed_emails`: it only adds, never removes. Do not print its values.
- Trying the flows by hand: register with an address from `ALLOWED_EMAILS` (an address that is not on the list, or one that already has an account, gets the same answer and no email), then open the link in Mailpit. Mailpit's API returns the link with `\u0026` for `&` and `\r\n` after it; clean both before calling it with curl. The first address on the list already registered cannot be registered again; to start over, delete the rows of `users` and `households` (they cascade) and keep `allowed_emails`.
- NetFree (the user's internet filter) opens HTTPS to some Google hosts (for example `www.googleapis.com`, used for the userinfo call) and re-signs it with its own root CA. Windows trusts it, the Linux container does not, so Google sign-in failed with "The SSL connection could not be established". Local fix, kept out of git: the NetFree roots (5 certificates, PEM) are in `certs/netfree-root.crt`, and the git-ignored `docker-compose.override.yml` (Compose reads it automatically) mounts `./certs` as `/extra-certs` and sets `SSL_CERT_DIR=/etc/ssl/certs:/extra-certs` for `web`. Neither exists on the cloud server, so nothing has to be removed there. Do not disable certificate validation to get around this. To check a host from the container: `docker compose exec -T web sh -c "echo | openssl s_client -connect HOST:443 -servername HOST"` and read the issuer.
- Google OAuth client (Google Cloud Console, project in Testing mode): the redirect URI is `http://localhost:8080/signin-google`; only the emails listed as Test users there can sign in, and they must also be in `allowed_emails`. In step 8 add a redirect URI with the real domain and decide how the secrets reach the server (a `.env` on the server, never git).
- Tests (`dotnet test`) need Docker running: they start a real Postgres with Testcontainers. The bash tool has no `python`; use `sed` or the editing tools.
- The `web` container applies migrations on start (`Database__MigrateOnStartup`), the worker must not.
- CI (`.github/workflows/ci.yml`) has three jobs: .NET build and test, React build, Docker image build (no push). It is green. Node 20 deprecation warnings on the actions are known and not urgent.

## Current state

- Step 1 (skeleton, Docker Compose, CI) is done and verified locally and in CI.
- Step 2 (auth, household, settings), done so far, covered by tests (128) and verified end to end in Docker with Mailpit, including 2.7 (the settings API, with the CSRF filter on):
  - Entities, migrations, household query filter with isolation tests (2.1-2.3).
  - Email + password: register for approved emails only, email confirmation, resend, forgot and reset password, login, logout, `me` (2.4א, 2.5).
  - Rate limiting and temporary account lockout (2.6).
- 2.7 (settings API: city, household name, four time windows) is done (`GET`/`PUT /api/settings`, covered by unit and API tests). Decisions agreed with the user: scope is city + household name + the four windows only (timezone, abroad flag, candle correction and email settings come with steps 3 and 7); no default windows (an unset window is returned empty); the Saturday-night window has only an end time; time values in JSON are `"HH:mm:ss"`. Done: (1) `TimeWindow.StartTime` is now nullable, migration `MakeTimeWindowStartOptional` created and applied to the Docker database; (2) write guard in `AppDbContext` (`HouseholdWriteGuard`, `IHouseholdOwned`, `DisableHouseholdWriteGuard()` used by `AccountCreator`). Then built: `SettingsService` and `ISettingsStore` (Service/Core, rules that answer with error codes, a window must start before it ends so a window across midnight is refused), `SettingsStore` (Data), and `GET`/`PUT /api/settings` (`[Authorize]`, household id only from the cookie). A window that is not sent in a `PUT` stays as it is; a window sent with empty times is cleared (its row is deleted). Enums travel in JSON as names ("Main", "SaturdayNight"). The CSRF filter (see Architecture decisions) was added right after 2.7.
- 2.8 (React screens) is done and was checked in the browser against the Docker stack (see "React app" below): login, register, email-confirmed result page, forgot and reset password, settings with sign-out, and a guard for signed-in pages. It has no automated tests yet (the CI React job only builds and lints).
- 2.4ב (Google sign-in) is done: server side built (see Architecture decisions), covered by tests (149 in total; `GoogleSignInServiceTests` for the rules with fakes, `ExternalAccountStoreTests` for the store and the rules on a real Postgres, `GoogleEndpointsTests` for the two endpoints), and verified by hand in the browser against the Docker stack: a new approved Google account was created (no password, email confirmed, household created). The React button (`GoogleButton`) and the `/login?google=0` message already existed from 2.8. Linking Google to an existing account that has a password is covered by `ExternalAccountStoreTests` (including that an unconfirmed account loses its password) but has not been tried by hand in the browser.
- Still to do in step 2, in this order of preference: 2.9 account deletion and data export, 2.10 final checks and CI. Account deletion must also remove the Google login rows (`user_logins`).
- Needed later: the supported city list (step 3), the Thursday reminder time (step 7), and whether system emails are also blocked on Shabbat (step 7; today they are always sent).

## React app (`client/`, built in 2.8)

Decisions the user made: axios for requests, Redux Toolkit for state, react-router-dom for pages.

- One axios instance, `src/api/apiClient.ts`, sends every request. No component calls axios or `fetch` directly. One small function per endpoint lives in `src/api/authApi.ts` and `src/api/settingsApi.ts`; screens call those.
- A request interceptor asks `GET /api/auth/csrf` before every POST/PUT/PATCH/DELETE and sets `X-CSRF-TOKEN`. A fresh token each time is deliberate (the token is bound to who is signed in, so sign-in and sign-out need no special handling). The token call uses plain axios, not the instance, or it would loop.
- A response interceptor turns every failure into an `ApiError` (`status`, `fieldCodes`). Status 0 means no answer.
- Error codes become Hebrew in `src/api/errorMessages.ts` (`messageFor`). Server texts are not shown, except that a login 401 uses one fixed message. A new server error code needs a line there.
- Register, forgot-password and login failures show fixed neutral messages, so the screens never reveal whether an email exists or is approved.
- Redux (`src/store`): one slice, `auth`, with `status` (`unknown` | `signedOut` | `signedIn`) and the account from `GET /api/auth/me`. `unknown` is separate so the page can wait instead of flashing the login screen. `App.tsx` calls `me` on load. Use the typed hooks in `store/hooks.ts`.
- Routes: `/`, `/login`, `/register`, `/forgot-password`, `/reset-password`, `/settings` (wrapped in `RequireAuth`). `/login?emailConfirmed=1|0` shows the result page that the email link ends on; the server redirects to those two fixed paths, so the screens depend on them. The reset email link opens `/reset-password?userId=&token=`.
- Register and reset-password ask for the password twice; the match is checked in the browser only.
- Settings: city is free text until the supported city list exists (step 3). Times are `"HH:mm"` in the form and `"HH:mm:ss"` on the wire. All four windows are sent on save; empty times clear a window. Saturday night sends an end time only.
- React and the server share one address. In production the web image serves React from `wwwroot` and the server falls back to `index.html` for any path. In development the Vite proxy sends `/api` and `/health` to `localhost:8080` (the Docker web container), so there is no CORS. If the addresses ever differ, plan CORS with credentials and the cookie settings first: the antiforgery cookie is SameSite=Strict and is not sent across sites.
- To see a React change at `localhost:8080`: `docker compose build web` (run in the background, it is slow), then `docker compose up -d --no-build`. Use a hard refresh if the old page shows. For fast feedback run `npm run dev` in `client/` (`localhost:5173`) against the running containers.

## Known gaps to close (do not forget)

- `GET /api/auth/confirm-email` changes data (it confirms the email) with a GET, because it is opened from an email link. Its long one-time token protects it, not the CSRF filter.
- Do not expose the server to the internet before step 8: the points below are open.
- Data Protection keys are stored in the `data_protection_keys` table without encryption (warning `XmlKeyManager[35]`). Anyone who can read the database or a backup can forge cookies. Encrypt them (for example with a certificate) in step 8.
- Rate limiting counts by client IP. Behind the reverse proxy every request will look like the proxy's address, so configure forwarded headers with known proxies only (never trust `X-Forwarded-For` from anyone), in step 8.
- The first start of `web` after the containers were recreated once failed with an Npgsql connection timeout and was fixed by Docker's restart. Consider a connection retry at startup in step 8.
- Household isolation for writes: `AppDbContext` refuses to save a row of another household while someone is signed in. Every new entity with a `household_id` must implement `IHouseholdOwned`, or it is not protected. Code that really must write across households (sign-up) switches the guard off with `using db.DisableHouseholdWriteGuard()`. Code with no household at all (seeding, the worker) is not checked.
- Google sign-in on the cloud (step 8): add the real redirect URI in Google Cloud Console, set the secrets on the server, and move the consent screen out of Testing mode only if people outside the Test users list will sign in. Two sign-ups with Google at the same moment for the same email end in a plain failure (`/login?google=0`), not an error.
- `forgot-password` and `resend-confirmation` are limited per IP only, not per target address. `reset-password` and `confirm-email` are not rate limited (their tokens are long).
- New households have an empty `City` until the city list exists. The settings screen takes free text for now.
- The React app has no automated tests. The household name kept in the Redux store (from `me`) is not refreshed after the settings are saved; no screen shows it yet.
- Two simultaneous sign-ups with the same email may end in a database error (500) instead of the usual answer. Rare, not handled.
- Sender name `Household Tasks` and address `no-reply@localhost` are placeholders until step 8.
