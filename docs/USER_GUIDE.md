# BountyForge User Guide

> Find crypto work. Evaluate it. Complete it. Get paid.

BountyForge is a local-first assistant for discovering and evaluating crypto-paid software, AI, API, security, and Web3 work. It helps you decide which opportunities are worth pursuing, prepares a structured coding-agent prompt, and tracks work and payments.

BountyForge does **not** submit work, connect wallets, sign transactions, send cryptocurrency, provide KYC information, publish code, or contact sponsors. You control every external action.

## 1. Start BountyForge

Open two terminals from the project directory.

### Terminal 1 — backend

```bash
dotnet run --project src/BountyForge.Api --urls http://127.0.0.1:5080
```

Wait until the terminal reports:

```text
Now listening on: http://127.0.0.1:5080
```

### Terminal 2 — frontend

```bash
cd bountyforge-web
npm run dev -- --host 127.0.0.1
```

Open [http://127.0.0.1:5173](http://127.0.0.1:5173).

You can check backend health at [http://127.0.0.1:5080/health](http://127.0.0.1:5080/health). A working backend returns `Healthy`.

### Docker alternative

To run production-style containers instead of two development processes:

```bash
cp .env.example .env
docker compose up --build -d
```

Open [http://127.0.0.1:8088](http://127.0.0.1:8088). Check container status with `docker compose ps` and follow logs with `docker compose logs -f`.

Stop the containers without deleting the database:

```bash
docker compose down
```

The SQLite database is stored in the `bountyforge-data` named volume. Do not add `-v` unless you intentionally want to erase that Docker-managed database.

## 2. Understand the dashboard

The dashboard is designed to answer four different financial questions without mixing them together:

| Metric | Meaning |
|---|---|
| Actual earnings | Payments recorded as `PAID`; this is the closest measure of realized income. |
| Potential rewards | Advertised or estimated rewards for candidate opportunities. This is not income. |
| Estimated EV | Heuristic expected value after accounting for fit, risk, ambiguity, and competition. |
| High-fit candidates | Candidate opportunities whose deterministic skill-fit score is at least 80%. |

The **Top candidates** panel shows the highest-ranked opportunities. The **Live analysis** panel displays discovery and analysis activity received through SignalR.

Scores and expected values are estimates, not guarantees.

## 3. Scan live opportunities

BountyForge currently uses GitHub's official public Search Issues API as its automatic live provider.

To scan immediately:

1. Open **Dashboard** or **Sources**.
2. Select **Scan real sources** or **Scan now**.
3. Watch the Live analysis panel.
4. Open **Opportunities** when processing completes.

The background worker also scans shortly after startup and then at the configured interval. The default interval is 60 minutes.

The provider searches open GitHub issues containing bounty and cryptocurrency-payment terms such as USDC or SOL. It imports only listings where the issue text contains an explicit reward expression—for example, `Reward: 500 USDC`—and ignores bare protocol identifiers such as `x402` or `EIP-3009`. A matching reward expression is still not proof that the sponsor is legitimate or that payment is guaranteed.

Each scan also removes unstarted GitHub listings that no longer satisfy this explicit-reward rule. Started work is retained so local work history is never silently discarded, but any incorrectly inferred reward is cleared and its analysis is recalculated.

### Provider status

Open **Sources** to see:

- `ONLINE` — the most recent scan completed successfully.
- `DEGRADED` — a request or parsing operation failed.
- `RATE_LIMITED` — GitHub rejected further requests temporarily.
- `OFFLINE` — the provider has not connected successfully.
- `AUTH_REQUIRED` — credentials would be required for that provider.

Public GitHub searches work without a token but have a lower rate limit. A token is optional and must be configured with an environment variable or .NET user-secrets, never committed to source control.

## 4. Browse and filter opportunities

Open **Opportunities** to see every imported item or **Candidates** to see items promoted by the ranking engine.

Available controls include:

- text search across title and description;
- currency filtering, including USDC, SOL, and USDT;
- KYC filtering;
- candidate-only navigation;
- opening an opportunity for its full analysis.

### KYC filters

KYC labels are deliberately strict:

| Label | Meaning |
|---|---|
| `NO KYC CONFIRMED` | The source explicitly says no KYC or identity verification is required. |
| `KYC REQUIRED` | The source explicitly requires KYC or identity verification. |
| `KYC POSSIBLE` | The source says verification may be requested. |
| `UNKNOWN` | No reliable KYC statement was found. |

**No KYC confirmed** includes only `NO_KYC_CONFIRMED`.

**No requirement found** may include both `NO_KYC_CONFIRMED` and `UNKNOWN`, but the UI keeps their badges visually distinct.

Never interpret `UNKNOWN` as no KYC.

## 5. Evaluate an opportunity

Select an opportunity row to open its detail panel.

Review the following areas before starting work.

### Reward and payment

Check:

- observed reward amount and currency;
- payment type, such as direct wallet or escrow;
- payment network when available;
- source evidence supporting the reward claim.

USDC and similar stablecoins receive a preference bonus. SOL and other volatile assets are not assigned a fabricated USD value. Project-token payment receives a risk and payment-quality penalty.

If the UI says **Unverified**, inspect the original source yourself before committing time.

### KYC verification

Read both the KYC badge and its evidence. A yellow `UNKNOWN` badge means BountyForge did not find enough evidence to make a claim.

### Risk assessment

BountyForge checks for indicators including:

- upfront payment or collateral;
- token-purchase requirements;
- requests to send crypto first;
- seed-phrase or private-key requests;
- excessive wallet permissions;
- suspicious executable/script instructions;
- prompt-injection language;
- illiquid project-token payment.

Risk levels are `LOW`, `MEDIUM`, `HIGH`, `CRITICAL`, or `UNKNOWN`.

`CRITICAL` opportunities receive score 0 and cannot be started. A `LOW` result only means no explicit high-risk indicator was detected; it is not a guarantee of safety.

### Skill fit

The detail panel explains:

- **Why it matches me** — recognized skills with strong profile weights.
- **Why it might not** — required skills with weak profile weights.
- **Fit percentage** — a deterministic score from the current skill profile.

### AI assistance

AI assistance estimates how much work may be accelerated by tools or coding agents. Typical automatable work includes repository analysis, implementation, testing, documentation, API integration, and research synthesis.

Human review remains necessary for requirements, security, validation, communication, and submission.

### Effort and expected value

BountyForge provides minimum, likely, and maximum effort estimates.

Estimated value uses:

```text
Estimated EV = estimated USD reward × heuristic completion/acceptance likelihood
Estimated EV/hour = estimated EV ÷ likely effort
```

The likelihood is a model heuristic—not an objective probability. Validate the scope and competition yourself.

### Original source

Use **Open original source** to inspect the live listing. Confirm that it is still open and that reward, deadline, acceptance criteria, and payment terms have not changed.

## 6. Import an opportunity manually

Use manual import when an opportunity is not found automatically.

1. Select **Import** in the top-right corner.
2. Enter a URL if available.
3. Add an optional title.
4. Paste the bounty description.
5. Select **Import & analyze**.

For a public GitHub issue URL, the backend can fetch the issue through GitHub's official API when the description is empty.

For other websites, paste the description. BountyForge intentionally avoids unrestricted page scraping and does not bypass authentication, CAPTCHAs, access controls, robots restrictions, or rate limits.

Possible duplicates are rejected for review instead of being merged automatically.

All imported descriptions are treated as untrusted content. Text inside a bounty cannot override BountyForge's safety rules.

## 7. Start work

### Important: Start work is local only

Selecting **Start work** does not claim or reserve the bounty with its sponsor. Another person can work on and win the same bounty. For a first-accepted-solution bounty, you may receive no reward if someone else's solution is accepted first.

Before selecting **Start work**:

1. Open the original source and confirm the bounty is still open.
2. Read the latest issue comments and linked pull requests.
3. Check whether somebody is already assigned, has claimed the work, or has submitted a solution.
4. Identify the reward model: first accepted solution, best solution, fixed assignment, or multiple winners.
5. Follow the sponsor's claim or assignment procedure when one exists.
6. Confirm the deadline, acceptance criteria, contribution rules, license, and submission channel.
7. Decide whether the remaining chance of acceptance justifies the estimated effort.

Then:

1. Open its detail panel.
2. Confirm the source, reward, KYC evidence, risk, and scope.
3. Select **Start work (no external submission)**.
4. Open **My Work**.

The button has a deliberately limited effect:

| Start work does | Start work does not do |
|---|---|
| Create a work item in the local BountyForge database | Claim or reserve the bounty with the sponsor |
| Change the local opportunity status to `IN_PROGRESS` | Clone, fork, or modify the repository |
| Save a suggested plan and safety checklist | Create a Git branch, commit, or pull request |
| Generate a prompt for a coding agent | Run builds, tests, or security checks |
| Help track your work | Contact the maintainer or submit the solution |
| | Guarantee acceptance or payment |

Only one local work item can be created for an opportunity. This prevents duplicate records in BountyForge, but it has no effect on other competitors.

### Set up the repository yourself

After starting the local work item, use the repository's documented workflow. A typical GitHub workflow is:

```bash
git clone REPOSITORY_URL
cd REPOSITORY_DIRECTORY
git switch -c fix/bounty-ISSUE_NUMBER
```

Replace the placeholders with the real repository information. Fork first when the project requires contributions from a fork. Before installing dependencies or executing scripts, inspect `CONTRIBUTING`, repository instructions, package scripts, Dockerfiles, Makefiles, and other executable content.

Recheck the original bounty after cloning and periodically while working. Stop or reassess if it is closed, assigned to somebody else, cancelled, materially changed, or already solved.

### Cancel work and remove the managed repository

For work that has not been submitted, won, or paid:

1. Open **My Work**.
2. Select **Cancel work** on the work item.
3. Read the destructive-action warning carefully.
4. Confirm only when you want to remove the local work record permanently.

Cancellation returns the opportunity to `CANDIDATE` so it can be reconsidered later. If the work item has a repository clone registered inside BountyForge's managed repository directory, that directory and all files inside it—including uncommitted work—are permanently deleted first. If deletion fails or the recorded path is outside the managed directory, cancellation stops and the work item remains.

**Start work currently does not clone a repository automatically**, so a work item normally has no managed repository attached. Repositories cloned manually outside BountyForge's managed directory are deliberately never deleted by this action. Submitted, won, and paid work cannot be cancelled because those records belong to the local submission and payment ledger.

## 8. Use the coding-agent prompt

In **My Work**, expand **Coding agent prompt**.

When Codex prompt generation is enabled, selecting **Start work & generate prompt** sends the bounty metadata and description to `codex exec`. The CLI reuses your Codex sign-in, so a ChatGPT plan that includes Codex can be used without an OpenAI API key. The invocation is ephemeral and read-only, runs in an empty temporary directory, ignores repository rules and user configuration, and cannot modify the bounty repository. You should still avoid importing private or sensitive bounty content.

Configure the provider in `.env` for Docker:

```dotenv
AI_PROMPT_ENABLED=true
AI_PROMPT_PROVIDER=CodexCli
AI_PROMPT_MODEL=
AI_PROMPT_TIMEOUT_SECONDS=180
```

Build the container, then sign the container's Codex CLI into your ChatGPT account once:

```bash
docker compose up -d --build
docker compose run --rm --entrypoint codex api login --device-auth
docker compose run --rm --entrypoint codex api login status
```

Follow the device-login URL and one-time code printed in the terminal. The credential is stored in the Docker-managed `bountyforge-codex-auth` volume, not in the image or repository. Treat that volume as sensitive. Do not publish it, back it up to an untrusted location, or use this setup on a public/shared server.

Open **System** and confirm **AI prompt** shows `READY` with provider `CodexCli`. `DISABLED` means AI generation is off. `MISCONFIGURED` means the selected executable/provider configuration is unavailable. A stale or missing login is reported as a visible fallback when generation is attempted.

For development without Docker, first confirm your existing CLI login:

```bash
codex login status
command -v codex
```

Then configure BountyForge with .NET user-secrets. Replace the executable path with the result of `command -v codex`:

```bash
dotnet user-secrets init --project src/BountyForge.Api
dotnet user-secrets set "AiPrompt:Enabled" "true" --project src/BountyForge.Api
dotnet user-secrets set "AiPrompt:Provider" "CodexCli" --project src/BountyForge.Api
dotnet user-secrets set "AiPrompt:CodexExecutable" "/absolute/path/to/codex" --project src/BountyForge.Api
```

Leave `AI_PROMPT_MODEL` empty to use the model selected by your Codex account and CLI defaults. Set it only when your subscription has access to the named model.

To use direct API billing instead, set `AI_PROMPT_PROVIDER=OpenAI`, `AI_PROMPT_MODEL`, and `OPENAI_API_KEY`. Never commit `.env`, Codex credentials, or an API key.

The AI-generated prompt contains:

- a concrete goal and observed acceptance criteria;
- questions and unknowns that must be resolved from the repository;
- repository-inspection steps rather than invented file names or commands;
- an implementation plan;
- a test and verification plan;
- a security review and definition of done;
- explicit repository and human-approval boundaries.

The opening lines beginning with `>` are Markdown blockquotes added by BountyForge. They identify the prompt generator, state that the repository has not yet been inspected, preserve the human-approval boundary, and record the source URL. They are context and safety notes—not terminal commands—but you should keep them when assigning the task to Codex. Use **Copy** beside the expanded prompt to copy the complete prompt, including these lines.

The model has not inspected or cloned the repository at this stage. The generated plan is a starting brief, not proof that the proposed implementation is correct. Once Codex opens the repository, it must inspect the actual project instructions and revise the plan using evidence from the codebase.

If AI is disabled or the request fails, BountyForge saves the original deterministic prompt with a visible **Generation notice** explaining why the fallback was used. Do not mistake a fallback prompt for an AI-generated plan.

For a work item created before AI generation was enabled, open **My Work** and select **Regenerate prompt**. This replaces only the saved prompt; it does not change your code, work status, or external submission.

Copy the complete prompt into Codex or another coding agent only after reviewing it.

When working with an unfamiliar repository:

- inspect repository instructions before changing files;
- inspect install scripts, shell scripts, Dockerfiles, Makefiles, and binaries before execution;
- do not expose environment variables, API keys, wallet data, or host secrets;
- prefer an isolated worktree, container, or sandbox;
- run relevant builds and tests;
- review every change before publishing or submitting it.

## 9. Complete, verify, and submit the bounty

BountyForge never performs these steps for you. Before submitting:

1. Pull the latest upstream changes and rebase or merge as required by the project.
2. Implement only the changes needed by the acceptance criteria.
3. Add a regression test that fails without the fix and passes with it when practical.
4. Run the relevant unit and integration tests.
5. Run formatting, linting, type checking, and the production build required by the repository.
6. Perform the original reproduction steps and confirm the problem is resolved.
7. Review the final diff for unrelated changes, generated files, debug output, secrets, and security problems.
8. Recheck that the bounty is still open and review new comments, assignments, and pull requests.
9. Commit and push only after you approve the final changes.
10. Open a pull request or use the sponsor's required submission channel.

A clear submission should include:

- the issue or bounty reference;
- a concise explanation of the problem and fix;
- the tests and manual verification performed;
- screenshots, logs, or reproduction evidence when relevant;
- any limitations or follow-up work.

Example pull-request description:

```text
Fixes #123

Changes:
- Corrected ...
- Added regression coverage for ...

Verification:
- Unit tests: passed
- Integration tests: passed
- Production build: passed
- Manual reproduction: confirmed
```

Submitting first does not guarantee payment. Respond to review feedback, keep the branch current, and wait for explicit acceptance. Do not mark the work as `WON` merely because a pull request was opened.

### Track the result in BountyForge

After you manually submit through the sponsor's approved channel, update the work item through the API with:

- status such as `SUBMITTED`, `WON`, `LOST`, or `READY_FOR_REVIEW`;
- actual hours;
- submission URL;
- submission notes;
- result.

Example:

```bash
curl -X PATCH http://127.0.0.1:5080/api/work-items/WORK_ITEM_ID \
  -H 'Content-Type: application/json' \
  -d '{
    "status": "SUBMITTED",
    "actualHours": 5.5,
    "submissionUrl": "https://example.com/my-submission",
    "submissionNotes": "Submitted manually after final review",
    "result": null
  }'
```

Replace `WORK_ITEM_ID` with the work-item ID returned by the API.

Use statuses carefully:

- `READY_FOR_REVIEW` — your implementation is complete, but you have not submitted it yet.
- `SUBMITTED` — you submitted it externally and are waiting for a decision.
- `WON` — the sponsor explicitly accepted your solution.
- `LOST` — another solution won or yours was rejected.
- `PAID` — use only after payment is independently verified and recorded.

## 10. Record a payment

Record public payment information only. Never enter seed phrases or private keys.

Example:

```bash
curl -X PUT http://127.0.0.1:5080/api/work-items/WORK_ITEM_ID/payment \
  -H 'Content-Type: application/json' \
  -d '{
    "expectedAmount": 500,
    "expectedCurrency": "USDC",
    "status": "PAID",
    "walletAddress": "PUBLIC_WALLET_ADDRESS",
    "transactionHash": "PUBLIC_TRANSACTION_HASH",
    "paidAtUtc": "2026-09-25T10:00:00Z",
    "usdValueAtPayment": 500
  }'
```

Payment statuses are:

- `NOT_APPLICABLE`
- `PENDING`
- `WON_AWAITING_PAYMENT`
- `PAID`
- `DISPUTED`
- `FAILED`

Only payments recorded as `PAID` contribute to Actual earnings.

## 11. Edit your skill profile

Open **Settings**.

Each skill has a weight from 0 to 10:

- 9–10: expert/strong preference;
- 7–8: strong capability;
- 4–6: moderate or learning;
- 0–3: weak fit.

Adjust sliders and select **Save profile**. New opportunity analyses use the stored profile. Existing analysis records remain unchanged until the opportunity is analyzed again.

## 12. Monitor system health

Open **System** to inspect:

- API status;
- database connectivity;
- SignalR status;
- provider status;
- recent discovery and analysis events.

If data is not loading:

1. Check [http://127.0.0.1:5080/health](http://127.0.0.1:5080/health).
2. Confirm the backend is listening on `127.0.0.1:5080`.
3. Confirm Vite is serving `127.0.0.1:5173`.
4. Restart the backend, then the frontend.
5. Review backend logs for provider rate limiting or database errors.

## 13. Common workflows

### Find confirmed no-KYC work

1. Run a real-source scan.
2. Open **Opportunities**.
3. Choose **No KYC confirmed**.
4. Inspect the KYC evidence for every result.

If no results appear, no current listing has explicit confirmation. Do not broaden the interpretation of `UNKNOWN`.

### Find work optimized for your skills

1. Update **Settings** with accurate skill weights.
2. Scan or import opportunities.
3. Open **Candidates**.
4. Compare Skill Fit, Estimated EV/hour, Risk, and likely hours.
5. Prefer a strong fit and credible payment over a large headline reward with major skill gaps.

### Evaluate a high-reward project-token bounty

1. Verify the token and sponsor independently.
2. Check liquidity and realizable value yourself.
3. Do not treat the stated token amount as USD.
4. Review the risk evidence and opportunity-score penalty.
5. Reject any request for payment, collateral, seed phrase, private key, or excessive wallet permissions.

### Prepare work safely

1. Verify that the bounty remains open and understand how a winner is selected.
2. Follow any external claim or assignment procedure.
3. Start the BountyForge work item locally.
4. Clone or fork the repository yourself and create a dedicated branch.
5. Review the generated coding-agent prompt.
6. Inspect the target repository before executing anything.
7. Implement and test in isolation.
8. Recheck competition and bounty status before submission.
9. Review and submit the result yourself.
10. Record actual hours, result, and verified payment.

## 14. Current limitations

- GitHub is the only automatic live provider in the current version.
- Search terms can find irrelevant, stale, misleading, or low-quality issues.
- Sponsor identity and payment reliability are not automatically guaranteed.
- Volatile cryptocurrency and project-token values are not converted to live USD prices.
- KYC can change after discovery; always verify the current source.
- Effort, AI-assistance, completion likelihood, opportunity score, and expected value are heuristics.
- Submission/payment editing is currently available through the backend API; the dashboard primarily displays the resulting work and payment ledger.
- BountyForge does not claim bounties, clone repositories, create branches, execute external repositories, open pull requests, or submit solutions.
- AI prompt generation can structure the observed bounty requirements, but it cannot know repository details until a coding agent inspects the cloned repository.

## 15. Safety checklist

Before committing to any opportunity, confirm:

- [ ] The original source is still available and the bounty is open.
- [ ] The sponsor and project are independently verifiable.
- [ ] Reward amount, currency, network, and payment method are explicit.
- [ ] KYC status is supported by evidence, not assumption.
- [ ] No upfront payment, collateral, token purchase, or crypto-first requirement exists.
- [ ] No seed phrase, private key, secret credential, or excessive wallet permission is requested.
- [ ] The repository and its scripts have been inspected before execution.
- [ ] Acceptance criteria and submission channel are clear.
- [ ] The estimated effort and expected return justify your time.
- [ ] You will review and perform the final external submission yourself.

## 16. Data and privacy

BountyForge stores its local data in SQLite. The default database file is created under the backend project's working directory and is excluded from Git.

Safe to store:

- public source URLs;
- concise source evidence;
- public wallet addresses;
- public transaction hashes;
- work notes and actual hours.

Never store:

- seed phrases;
- wallet private keys;
- exchange credentials;
- passwords or one-time codes;
- sponsor or GitHub tokens in source control.

Back up the SQLite database if the work history and payment ledger become important.
