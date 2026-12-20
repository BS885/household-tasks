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

## Environment on the user's machine (Windows 11)

- `docker` is not on PATH in the Claude session. Use `C:\Users\User\AppData\Local\Programs\DockerDesktop\resources\bin\docker.exe` (or add that folder to PATH for the session).
- Docker Desktop must use the WSL 2 engine. The Docker VMM (beta) engine hung and could not start any container.
- The network is slow. A full image build takes about 14 minutes the first time. Run long builds in the background and do not start a second copy. Resetting Docker deletes local images, so a rebuild is then needed.
- Start services with `docker compose up -d --no-build` when the image already exists. Plain `up` rebuilds and re-pulls `docker/dockerfile:1`, which is slow here.
- Compose requires `POSTGRES_PASSWORD` in `.env` (see `.env.example`). `.env` is git-ignored. Postgres is intentionally not published to the host.
- Ports: web `8080`, Mailpit UI `8025`.
- CI (`.github/workflows/ci.yml`) has three jobs: .NET build and test, React build, Docker image build (no push). It is green. Node 20 deprecation warnings on the actions are known and not urgent.

## Current state

- Step 1 (skeleton, Docker Compose, CI) is done and verified locally and in CI.
- Next: step 2 – auth with an approved-email list, household and settings (see spec sections 3.1, 3.2, 8, 12). Expected pieces: ASP.NET Core Identity with Google, `allowed_emails`, `households`, `time_windows`, EF Core migrations, a query filter by `household_id` with an isolation test, rate limiting, settings screen, account deletion and data export.
- Needed from the user for step 2: a Google OAuth client (client ID and secret, passed through `.env` or user-secrets), and the first approved email addresses.
- Needed later: the supported city list (step 3), the Thursday reminder time (step 7), and whether system emails are also blocked on Shabbat (step 7).
