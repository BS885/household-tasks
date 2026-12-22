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
- Never reveal whether an email exists or is approved: register, resend, forgot-password and every login failure answer identically. The password is validated before the approved list for the same reason.
- All emails go through `IEmailSender` (Core). The implementation uses MailKit over SMTP: Mailpit locally, Brevo in step 8. Email text lives in `Service/Auth/AccountEmails.cs`.
- Rate limits and account lockout (spec section 12) are configured in `appsettings.json` (`RateLimiting`); lockout is 5 wrong passwords then 15 minutes.
- EF Core, Identity and Npgsql packages are pinned (EF 9.0.23); keep the EF packages on one version. `dotnet-ef` is a local tool (`dotnet ef`). Review the generated SQL of each migration before applying it.

## Environment on the user's machine (Windows 11)

- `docker` is not on PATH in the Claude session. Use `C:\Users\User\AppData\Local\Programs\DockerDesktop\resources\bin\docker.exe` (or add that folder to PATH for the session).
- Docker Desktop must use the WSL 2 engine. The Docker VMM (beta) engine hung and could not start any container.
- The network is slow. A full image build takes about 14 minutes the first time. Run long builds in the background and do not start a second copy. Resetting Docker deletes local images, so a rebuild is then needed.
- Start services with `docker compose up -d --no-build` when the image already exists. Plain `up` rebuilds and re-pulls `docker/dockerfile:1`, which is slow here.
- Compose requires `POSTGRES_PASSWORD` in `.env` (see `.env.example`). `.env` is git-ignored. Postgres is intentionally not published to the host.
- Ports: web `8080`, Mailpit UI `8025`, Adminer `127.0.0.1:8081` (only with `docker compose --profile tools up -d adminer`).
- Look at the database with `docker compose exec -T postgres sh -c 'psql -U $POSTGRES_USER -d $POSTGRES_DB'` and pipe the SQL through stdin (avoids PowerShell quoting). Use `docker compose config --quiet`, never plain `config`, so the password is not printed.
- `.env` also holds `ALLOWED_EMAILS` (comma separated). On web start it is added to `allowed_emails`: it only adds, never removes. Do not print its values.
- Tests (`dotnet test`) need Docker running: they start a real Postgres with Testcontainers. The bash tool has no `python`; use `sed` or the editing tools.
- The `web` container applies migrations on start (`Database__MigrateOnStartup`), the worker must not.
- CI (`.github/workflows/ci.yml`) has three jobs: .NET build and test, React build, Docker image build (no push). It is green. Node 20 deprecation warnings on the actions are known and not urgent.

## Current state

- Step 1 (skeleton, Docker Compose, CI) is done and verified locally and in CI.
- Step 2 (auth, household, settings), done so far, covered by tests (90) and verified end to end in Docker with Mailpit (except the 2.7 items below, which are not applied to the Docker database yet):
  - Entities, migrations, household query filter with isolation tests (2.1-2.3).
  - Email + password: register for approved emails only, email confirmation, resend, forgot and reset password, login, logout, `me` (2.4א, 2.5).
  - Rate limiting and temporary account lockout (2.6).
- 2.7 (settings API: city, household name, four time windows) is in progress. Decisions agreed with the user: scope is city + household name + the four windows only (timezone, abroad flag, candle correction and email settings come with steps 3 and 7); no default windows (an unset window is returned empty); the Saturday-night window has only an end time; time values in JSON are `"HH:mm:ss"`. Done: (1) `TimeWindow.StartTime` is now nullable, migration `MakeTimeWindowStartOptional` created (NOT yet applied to the Docker database: rebuild the image and restart web); (2) write guard in `AppDbContext` (`HouseholdWriteGuard`, `IHouseholdOwned`, `DisableHouseholdWriteGuard()` used by `AccountCreator`). Next: (3) `SettingsService` with its rules and `ISettingsStore` in Core, with unit tests; (4) store implementation in Data; (5) `GET`/`PUT /api/settings` (`[Authorize]`, household id only from the cookie); (6) tests, including that one household cannot read or change another's settings.
- Still to do in step 2 after 2.7, in this order of preference: 2.8 React screens (login, register, settings, plus the `/login` and `/reset-password` pages that the email links open), 2.4ב Google sign-in, 2.9 account deletion and data export, 2.10 final checks and CI.
- Needed from the user for step 2: a Google OAuth client (client ID and secret, through `.env` or user-secrets) for 2.4ב.
- Needed later: the supported city list (step 3), the Thursday reminder time (step 7), and whether system emails are also blocked on Shabbat (step 7; today they are always sent).

## Known gaps to close (do not forget)

- CSRF protection (antiforgery token for POST/PUT/DELETE under `/api`) was postponed on purpose. Register, login, logout and the other POST endpoints have none yet. Add it before the first real endpoints that change data, and in any case before exposing the server.
- Do not expose the server to the internet before step 8: the points below are open.
- Data Protection keys are stored in the `data_protection_keys` table without encryption (warning `XmlKeyManager[35]`). Anyone who can read the database or a backup can forge cookies. Encrypt them (for example with a certificate) in step 8.
- Rate limiting counts by client IP. Behind the reverse proxy every request will look like the proxy's address, so configure forwarded headers with known proxies only (never trust `X-Forwarded-For` from anyone), in step 8.
- The first start of `web` after the containers were recreated once failed with an Npgsql connection timeout and was fixed by Docker's restart. Consider a connection retry at startup in step 8.
- Household isolation for writes: `AppDbContext` refuses to save a row of another household while someone is signed in. Every new entity with a `household_id` must implement `IHouseholdOwned`, or it is not protected. Code that really must write across households (sign-up) switches the guard off with `using db.DisableHouseholdWriteGuard()`. Code with no household at all (seeding, the worker) is not checked.
- `forgot-password` and `resend-confirmation` are limited per IP only, not per target address. `reset-password` and `confirm-email` are not rate limited (their tokens are long).
- New households have an empty `City` until the city list and the settings screen exist.
- Two simultaneous sign-ups with the same email may end in a database error (500) instead of the usual answer. Rare, not handled.
- Sender name `Household Tasks` and address `no-reply@localhost` are placeholders until step 8.
