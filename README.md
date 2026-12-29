# BountyForge

**Find crypto work. Evaluate it. Complete it. Get paid.**

BountyForge is a production-oriented, local-first Crypto Bounty Intelligence and Work Assistant. It discovers or imports software/AI/security/Web3 work, preserves source evidence, evaluates fit and risk deterministically, estimates effort and expected value, prepares a coding-agent prompt, and tracks manual submissions and actual payments.

For day-to-day usage, see the [BountyForge User Guide](docs/USER_GUIDE.md).

It is not a trading, token-farming, wallet, or autonomous submission tool. BountyForge never submits work, connects a wallet, signs transactions, sends crypto, supplies KYC data, publishes code, or contacts a sponsor.

## Architecture

```mermaid
flowchart LR
  G[GitHub public REST API] --> P[IBountyProvider]
  M[Manual URL or text] --> N[Normalizer]
  P --> N
  N --> D[Duplicate review]
  D --> A[Deterministic analyzers]
  A --> S[(SQLite / EF Core)]
  A --> H[SignalR activity hub]
  S --> API[ASP.NET Core API]
  H --> UI[React dashboard]
  API --> UI
  UI --> W[Work item + agent prompt]
  W --> R[Manual submission and payment record]
```

Projects:

- `BountyForge.Domain` — entities and enums.
- `BountyForge.Application` — provider contracts, normalization, KYC/payment/risk/fit/effort/ranking/EV logic, prompt generation.
- `BountyForge.Infrastructure` — EF Core SQLite persistence, migrations, GitHub REST provider.
- `BountyForge.Workers` — isolated periodic discovery and provider-health processing.
- `BountyForge.Api` — REST endpoints, SignalR, health, dependency wiring.
- `BountyForge.Tests` — xUnit coverage for safety and analysis behavior.
- `bountyforge-web` — React 19, TypeScript, Vite, Tailwind CSS, SignalR client (with paginated views, prompt copy actions, and work cancellation).

## Requirements

- .NET SDK 10
- Node.js 22+ and npm

No cloud infrastructure or Docker is required for the standard local workflow.

## Run locally

Restore and run the backend:

```bash
dotnet restore BountyForge.slnx
dotnet run --project src/BountyForge.Api --urls http://localhost:5080
```

In another terminal:

```bash
cd bountyforge-web
npm install
npm run dev
```

Open `http://localhost:5173`. Vite proxies API and SignalR traffic to port 5080.

### Run with Docker

Docker is optional. To build and run the production containers:

```bash
cp .env.example .env
docker compose up --build -d
```

Open `http://127.0.0.1:8088`. Nginx serves the React build and proxies `/api` and SignalR `/hubs` traffic to the internal API container.

Useful commands:

```bash
docker compose ps
docker compose logs -f
docker compose down
```

SQLite data is stored in the named `bountyforge-data` volume and managed repository clones use `bountyforge-repositories`; both survive ordinary container recreation. `docker compose down -v` deletes these volumes and all Docker-stored BountyForge data and clones, so use it only when a full reset is intended.

Set `GITHUB_TOKEN` only in the local `.env` file if a higher GitHub API rate limit is needed. AI-assisted prompts default to the Codex CLI provider, which can reuse a ChatGPT-authenticated Codex subscription and does not require an OpenAI API key. The Docker container keeps its Codex login in the separate `bountyforge-codex-auth` volume. See the user guide for the one-time sign-in command. The API is not published directly to the host; browser traffic goes through Nginx on `BOUNTYFORGE_PORT`.

Build, lint, and test:

```bash
dotnet build BountyForge.slnx
dotnet test tests/BountyForge.Tests
cd bountyforge-web && npm run lint && npm run build
```

## Configuration

Configuration lives in `src/BountyForge.Api/appsettings.json` under `BountyForge` and `AiPrompt`:

- scan interval (`ScanIntervalMinutes`, minimum 5 minutes) and `ManagedRepositoriesRoot` (defaults to `.bountyforge/repositories`, or `/data/repositories` in Docker);
- minimum reward, minimum skill fit, maximum risk, and preferred currencies/categories;
- transparent ranking component weights;
- AI prompt settings (`Enabled`, `Provider`: `CodexCli` or `OpenAI`, `Model`, `TimeoutSeconds` clamped to 30–600s, `MaxOutputTokens`).

The seeded skill profile is editable in Settings. New analysis uses the current stored profile. SQLite defaults to `bountyforge.db`; override `ConnectionStrings__BountyForge` to change it.

GitHub public search works without credentials but has a lower rate limit. For a higher public-data allowance, set a token with environment variables or user-secrets—never source control:

```bash
dotnet user-secrets init --project src/BountyForge.Api
dotnet user-secrets set "GitHub:Token" "YOUR_TOKEN" --project src/BountyForge.Api
```

## Real provider and manual import

The real ingestion path uses GitHub's documented public Search Issues REST endpoint (`is:issue is:open bounty` with `USDC` or `SOL`). It sends a product user-agent, uses the current versioned API header (`2026-03-10`), honors 403/429 rate limiting, retries only safe transient GET failures (`SafeRetryHandler`), and records provider health. It does not scrape pages or bypass access controls.

To avoid false-positive rewards, GitHub discovery only imports issues containing an explicit reward offer (ignoring bare protocol identifiers like `x402` or `EIP-3009`). On each scan, unstarted GitHub listings that no longer meet this rule are removed, while started work items are retained with any inferred reward cleared and re-analyzed.

Manual import accepts a GitHub issue URL (read through the official API) or pasted title/description. For other URLs, paste the description because BountyForge intentionally does not perform unrestricted page scraping. Possible duplicates are rejected for review rather than merged automatically.

To add a provider, implement `IBountyProvider`, return only observed data, register it with dependency injection, and add parser tests. Prefer an official API, RSS/Atom, GraphQL, or another documented structured endpoint. If none exists, keep the source manual-only.

## Evidence, KYC, and payment rules

KYC is one of:

- `NO_KYC_CONFIRMED` — only explicit source language can produce this state.
- `KYC_REQUIRED`
- `KYC_POSSIBLE`
- `UNKNOWN` — the default when nothing reliable is stated.

The **No KYC only** filter includes only `NO_KYC_CONFIRMED`. **No requirement found** may include confirmed and unknown records while keeping their badges visually distinct. Reward, KYC, and source claims store concise evidence snippets and confidence.

Stablecoin amounts can be treated as approximate USD for ranking. Volatile coins and project tokens do not receive fabricated USD values. Project tokens receive a risk/payment-quality penalty.

## Ranking and expected value

The score is a configurable weighted sum of skill fit, estimated reward efficiency, AI acceleration, payment quality, KYC preference, source reliability, and competition, minus risk. Critical risk always yields score 0 and cannot be started. The calculation and each component are stored on the analysis.

Expected value is a clearly labeled heuristic:

```text
estimated EV = observed/estimated USD reward × heuristic completion/acceptance likelihood
estimated EV/hour = estimated EV ÷ likely hours
```

The likelihood is not presented as an objective fact. It depends on fit, risk, competition structure, and ambiguity. Potential and estimated value are always separate from actual paid income.

## AI work assistant and security

When configured, BountyForge invokes `codex exec` in ephemeral, read-only, non-interactive mode to turn verified bounty metadata into a more actionable coding-agent task brief. Codex CLI can reuse the user's ChatGPT subscription login. The CLI runs in an empty temporary directory, ignores project rules and user configuration, cannot edit files, and receives bounty data over standard input. An OpenAI API-key provider remains available as an alternative. If AI generation is disabled, misconfigured, unavailable, or returns no usable text, the saved prompt visibly identifies that a deterministic fallback was used.

The AI-generated brief separates observed requirements from unknown repository details, requires repository inspection/build/tests/security review, and retains the human approval boundary. It does not inspect or clone the repository, so its repository-specific assumptions must still be verified by the coding agent after the repository is opened.

Bounty descriptions, issues, repository files, comments, and README content are untrusted. Text requesting a seed phrase/private key, crypto first, or prompt-injection behavior is flagged. BountyForge never stores wallet secrets; payment tracking accepts only public address and transaction data. Do not execute scripts, install hooks, run binaries, or expose host environment variables from an unfamiliar bounty repository without inspection and isolation.

## Database and migrations

EF Core uses SQLite for V1 and provider-neutral entities to keep a later PostgreSQL move practical. The initial migration is under `src/BountyForge.Infrastructure/Persistence/Migrations` and runs at startup.

Create a future migration with the repository-local tool:

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add Name --project src/BountyForge.Infrastructure --startup-project src/BountyForge.Api --output-dir Persistence/Migrations
```

## Main API

- `GET /api/dashboard`
- `GET /api/opportunities` and `GET /api/opportunities/{id}`
- `POST /api/opportunities/import`
- `POST /api/providers/scan`
- `POST /api/opportunities/{id}/start`
- `GET/PATCH /api/work-items`
- `DELETE /api/work-items/{id}` — cancel unsubmitted work and safely delete its managed repository clone (enforces root-directory confinement and symlink checks via `ManagedRepositoryCleaner`; submitted, won, or paid items are retained).
- `POST /api/work-items/{id}/prompt/regenerate`
- `PUT /api/work-items/{id}/payment`
- `GET/PUT /api/settings/skills`
- `GET /api/system`, `GET /health`
- SignalR: `/hubs/activity`

Submission and payment mutations only update the local ledger. They do not perform external actions.

## SQLite security note

The default EF Core SQLite meta-package currently selects an embedded native bundle affected by `GHSA-2m69-gcr7-jv3q`, for which NuGet lists no patched package version. BountyForge therefore uses `Microsoft.EntityFrameworkCore.Sqlite.Core` with `SQLitePCLRaw.bundle_sqlite3`, loading the operating system SQLite instead. Keep the host SQLite current (3.50.2 or newer for that advisory); the verified development host uses SQLite 3.54.0.
