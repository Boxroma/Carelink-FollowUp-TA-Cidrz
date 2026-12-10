# CareLink Follow-Up: vertical slice

A thin working slice of CareLink Follow-Up: the follow-up API (C# / .NET 10, PostgreSQL) and the follow-up list screen (React + TypeScript) that calls it. All data is invented.

| Document | Section |
|---|---|
| [A-architecture.md](A-architecture.md) | A: architecture and trade-offs |
| This README | B1 / B2 (API and screen) and H |
| [C-review.md](C-review.md) | C: code review and refactor |
| [D-resilience.md](D-resilience.md) | D: resilience, offline, duplicates |
| [E-presentation.pdf](E-presentation.pdf) | E: slides |
| [F-practice.md](F-practice.md) | F: delivery and engineering practice |
| [G-briefing.md](G-briefing.md) | G: executive briefing |
| [declaration.md](declaration.md) | Tool-use declaration |

## Project layout

```text
src/                             all source code
  api/                           .NET solution (CareLink.FollowUp.slnx)
    src/CareLink.FollowUp.Api/   the API, with its EF Core migrations
    tests/                       API tests (xUnit + Testcontainers)
    seed/seed.sql                seed script
  web/                           the React screen; its tests sit beside it (*.test.tsx)
  scripts/                       setup, seed, test and slide-rendering scripts
  slides/                        HTML source of E-presentation.pdf
  docker-compose.yml             PostgreSQL for development
*.md, E-presentation.pdf         the written sections (table above)
global.json, dotnet-tools.json   .NET SDK pin and the EF Core tool (must stay at the root)
```

Tests sit next to the code they test, as is usual for .NET and Vite projects. See [Tests](#tests) for what they cover and the one command that runs them all.

## What I built

**API** (`src/api/`)
- `GET /api/follow-up`: the follow-up list. The whole rule runs in one SQL query in the database: filter by facility and status, `overdue_days`, `reference_date`, sort by days overdue, paging with a total.
- `POST /api/follow-up/{id}/contacted`: records a contact attempt and returns 204. It is **safe to replay**: an optional `Idempotency-Key` header (a UUID) becomes the contact attempt's id, so a retried request is recorded once. The same key with a different body gets 409.
- `GET /api/facilities` (added): the facilities the caller may view, for the screen's dropdown.
- Migration from empty (EF Core), SQL seed script (100,000 patients and 400,000 visits in about 10 seconds; the list then answers in 30–60 ms per page), 64 automated tests against a real Postgres.
- Role-based access, one error shape for every error, JSON logs with a correlation id.

**Screen** (`src/web/`)
- Follow-up list with facility, status and sort filters, Previous/Next paging, loading, empty and error states with retry, and a "Mark contacted" button for clinicians.
- A development-only "Signed in as" picker to switch between a clinician and a district officer and see the role rules work.

**What I simplified**
- **Sign-in** uses static tokens from configuration. In production: OIDC sign-in against the Ministry's identity provider (e.g. Keycloak), short-lived JWTs validated by the API, roles and facility as claims. Only the authentication handler changes; the endpoints read claims already.
- **The screen is online-only.** The offline design (service worker, IndexedDB cache, queued actions) is in Section A and D; the slice shows the server half of it (replay-safe POST, client-held idempotency key).
- **Only the POST is replay-safe.** Other writes would follow the same pattern.
- **No rate limiting**, so 429 is never returned even though the contract lists it.

## Stack and why

| Part | Choice | Why |
|---|---|---|
| API | C# / .NET 10 (LTS), minimal APIs | Strong typing, mature migrations; .NET 8 support ends November 2026, before go-live. |
| Database | PostgreSQL 17 in Docker | Real `date` type, `LATERAL` joins for "latest visit per patient", check constraints. One command to start. |
| Data access | EF Core for schema and writes; one hand-written SQL query for the list | The rule lives in one readable statement that runs in the database. |
| API tests | xUnit + Testcontainers | Tests run the real SQL against a throwaway Postgres. Nothing to set up first. |
| Screen | React + TypeScript, Vite, plain CSS | The pack's preferred stack; small bundle (about 70 KB gzipped), compiled for older browsers. No UI library, so the markup and keyboard behaviour are fully under control. |
| Screen tests | Vitest + React Testing Library | Tests what the user sees and can do, through the accessibility tree. |

Rejected alternatives and the reasons are in [A-architecture.md](A-architecture.md).

## Run it from a clean machine

**You need:** Docker (running), the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), version 10.0.400 or newer (pinned in `global.json`; older 10.0 SDKs are refused), and Node.js 22.12 or newer. macOS, Linux or Windows (use Git Bash or WSL for the `src/scripts/*.sh` files).

```bash
git clone https://github.com/Boxroma/Carelink-FollowUp-TA-Cidrz.git carelink-follow-up
cd carelink-follow-up

# 1. Database, schema, seed data (10,000 patients / 40,000 visits), web packages
src/scripts/setup.sh

# 2. Start the API (http://localhost:5080). Leave it running.
dotnet run --project src/api/src/CareLink.FollowUp.Api --launch-profile http

# 3. In a second terminal, start the screen and open http://localhost:5173
npm run dev --prefix src/web
```

**Run all the tests** with one command (Docker must be running; the API tests start their own database):

```bash
src/scripts/test.sh
```

**Seed at full volume** (100,000 patients, 400,000 visits). This wipes and refills the database:

```bash
src/scripts/seed.sh 100000 400000
```

**Development tokens** (from `appsettings.Development.json`):

| Token | Who |
|---|---|
| `dev-clinician-0101` | Clinician at FAC-0101, Mwansa Urban Clinic: reads and writes for that facility |
| `dev-clinician-0207` | Clinician at FAC-0207, Kalemba Rural Health Centre |
| `dev-district-officer` | District officer: reads every facility, cannot write |

**See the worked examples from section 15.5 through the API.** In the normal seed the six starter patients share their facilities with thousands of generated ones. Seeding with no generated data leaves only the starter data, and the call returns exactly the five listed patients (Chipo Zulu is not listed):

```bash
src/scripts/seed.sh 0 0
```

```bash
curl -H "Authorization: Bearer dev-clinician-0101" \
  "http://localhost:5080/api/follow-up?facility_id=FAC-0101&reference_date=2026-10-06"
```

The automated tests reproduce the same table (`FollowUpRuleTests.Worked_examples_from_section_15_5`). Run `src/scripts/seed.sh` again to get the generated data back.

```bash
curl -i -X POST -H "Authorization: Bearer dev-clinician-0101" -H "Content-Type: application/json" \
  -H "Idempotency-Key: 3f1c7a52-9e0b-4d55-a6a1-2b7f0c9d1e44" \
  -d '{"contacted_at":"2026-10-06T07:30:00Z","note":"Phoned"}' \
  "http://localhost:5080/api/follow-up/<id from the list>/contacted"
```

Stop the database with `docker compose -f src/docker-compose.yml down` (add `-v` to delete its data).

## Assumptions

### The follow-up rule's open edge cases

| Case | My reading | Why |
|---|---|---|
| Two visits on the same `visit_date` | The **most recently recorded** one (`created_at`, then `id`) is the latest visit. | The last entry reflects the clinician's latest decision, such as a correction. Fully deterministic. |
| `next_appointment_date` equals its own `visit_date` | A **normal appointment**: due soon that day, missed from the next day. | The schema allows it ("not before visit_date"); it means "come back today". Ignoring it could silently lose a real return. |
| A `visit_date` in the future already in the database | **Ignored**: only visits on or before R count. | Back-dated queries stay reproducible, and a bad date can't hide a patient. A check constraint stops new future visits (judged in CAT). |

### Other assumptions

- **Dates.** "Today" is the calendar date in CAT (Africa/Lusaka), from an injectable clock. `days_overdue` is a whole-day date difference; no times are involved.
- **`reference_date`** may be any valid date, including a future one ("who will be overdue next week").
- **`overdue_days`** may be 0 to 365. With 0, every past appointment is overdue and nothing is missed.
- **`facility_id` is required** for every caller, district officers included (the contract lists it as a parameter). An unknown facility returns 404 rather than an empty list.
- **Order of checks:** 400 (bad input), then 403 (not allowed), then 404 (not found), so a clinician can't probe which facilities exist.
- **Sort ties** are broken by `patient_number`, so pages are stable.
- **Default sort** is most overdue first.
- **`status`** may be repeated (`status=a&status=b`) or comma-separated (`status=a,b`).
- **POST `{id}`** is the patient id returned by GET. `recorded_by` comes from the token, never the body. `contacted_at` may not be more than 5 minutes in the future (clock drift on old PCs).

### What I added to the schema, and why

- **A `facility` table** (`id`, `name`, `district`), referenced by `patient.facility_id`. It supplies `facility_name`, rejects unknown facility codes, and allows district scoping later.
- **UUID primary keys.** Offline clients can create records without asking the server, which the replay-safe sync design depends on.
- **Check constraints**: allowed values for `sex` and `visit_type`; `next_appointment_date >= visit_date`; `visit_date` not in the future (CAT).
- **Indexes:**
  - `visit (patient_id, visit_date DESC, created_at DESC, id DESC)`: each patient's latest visit as of R is one index lookup.
  - `patient (facility_id, patient_number)`, unique: patient numbers are unique within a facility, and it serves "patients at facility X".
  - `contact_attempt (patient_id, contacted_at DESC)`: last contact attempt per patient.
- **No cascading deletes.** Deleting a patient never silently removes clinical records.

## Tests

69 automated tests, all run by `src/scripts/test.sh`:

| Suite | Where | Tests | What it covers |
|---|---|---|---|
| Follow-up rule | `src/api/tests/CareLink.FollowUp.Api.Tests/FollowUpRuleTests.cs` | 18 | The worked examples from section 15.5; each status boundary (−8, −7, 0, 1, 7, 8 days); `overdue_days` moving the missed/overdue line; latest visit wins; the three open edge cases; `reference_date` defaulting to today in CAT |
| List queries | `.../FollowUpQueryTests.cs` | 20 | Status and facility filters, both sort orders, paging with a stable total, last contact attempt, nine kinds of invalid input (400), unknown facility (404) |
| Contact POST | `.../ContactedTests.cs` | 16 | 204 and the contact showing in the list; a replay with the same `Idempotency-Key` recorded once; 409 when a key is reused for a different body or patient; 403 for district officers and other facilities; 400, 401 and 404 cases |
| Access | `.../AuthTests.cs`, `.../FacilityTests.cs` | 7 + 3 | 401 without or with an unknown token; who may read which facility; correlation id echoed, unsafe ones replaced; facility list per role |
| Screen | `src/web/src/FollowUpScreen.test.tsx` | 5 | Loading, empty, loaded with status as a word, error with retry, facility error tied to its field |

The API tests run the real SQL against a throwaway PostgreSQL started by Testcontainers. Run one suite on its own with `dotnet test src/api` or `npm test --prefix src/web`.

## Errors, logging and access

- **Errors** always use `{ "error": { "code", "message", "correlation_id" } }` with 400, 401, 403, 404, 409 or 500. Unexpected exceptions become a 500 in the same shape.
- **Logs** are JSON, one line per request, with a correlation id taken from `X-Correlation-Id` (if safe) or generated, and returned in the response. They contain method, path, status, duration, user and role. They **never** contain query strings, bodies, headers, tokens, names or phone numbers. Database error details stay off (Npgsql's default).
- **Access:** `CLINICIAN` reads and writes for their own facility only. `DISTRICT_OFFICER` reads every facility and gets 403 on any write.

## Screen

### What I tested, and why

The screen tests cover **loading, empty, error-with-retry, and a facility error tied to its field**. These are what a clinic sees when the network is slow or drops, which is daily life for 1,100 of the 1,500 facilities. A screen that blanks out or shows nothing on failure would stop staff working. The service layer is replaced at its module boundary, so the tests check behaviour without a running API.

The follow-up rule itself is tested where it lives: in the API tests, against the real SQL. That includes every worked example and each boundary (−8, −7, 0, 1, n, n+1).

Not yet tested (next): that status is never shown by colour alone, that filters build the right request, and the service's error mapping.

### Three accessibility decisions

1. **Status is never colour alone.** Each row shows the word (Due soon, Missed, Overdue) plus a distinct shape: an empty ring, a half-filled ring, a solid dot. Colour is only an extra cue. The shape is hidden from screen readers, which read the word.
2. **Real HTML for real controls.** The list is a `<table>` with a caption, column headers and row headers (the patient). Every control has a visible `<label>`, and the statuses are a `<fieldset>` with a `<legend>`. Errors use `role="alert"`, and a facility loading error is tied to its field with `aria-describedby` and `aria-invalid`.
3. **Keyboard focus is never lost.**
   - While a new page loads, the previous one stays on screen (`aria-busy`), so the "Next page" button you pressed keeps focus instead of vanishing.
   - Save buttons use `aria-disabled` rather than `disabled` for the same reason.
   - Each "Mark contacted" button includes the patient's name for screen readers, so they don't hear twenty identical buttons.

**One thing I chose not to do:** custom keyboard shortcuts (for example a key to jump to the next overdue patient). Native Tab order is predictable and works with every screen reader. Shortcuts can clash with screen-reader keys and need to be discoverable and documented. I would add them only after watching staff use the screen.

### Keeping it usable with 10,000 records on a 4 GB clinic computer

- **Never load everything.** The server already filters, sorts and pages, so the browser holds 50 rows at a time, not 10,000. That is the most important decision, and it is built.
- **Find, don't scroll.** Add a server-side search by name or patient number, so staff jump to a patient rather than paging through hundreds.
- **If staff need one long list,** render only the visible rows (virtualisation, e.g. `react-window`) with fixed row heights. Keep `aria-rowcount` and `aria-rowindex` so screen readers still know the size and position.
- **Offline cache in IndexedDB, not memory.** When offline support is added, cache pages on disk and read them page by page; holding 10,000 records in JavaScript memory competes with the rest of the browser on a 4 GB machine.
- **Measure on the real target.** Chrome DevTools with 4× CPU slowdown and a low-end device profile, plus one actual clinic PC, before and after each change.

## What I left out, and what I'd do next

1. **Offline support in the screen:** service worker for the app shell, IndexedDB cache of the list, a queue of contact attempts replayed with their idempotency keys.
2. **Real sign-in:** OIDC, short-lived tokens, refresh, and the offline-session rules from Section A.
3. **More screen tests:** status-as-words, filters-to-request, service error mapping. An automated accessibility check (axe) in CI.
4. **Rate limiting** per user (429), and making `Idempotency-Key` required for all writes.
5. **Load test** the list query at full volume and many facilities. Add a denormalised "current appointment" column or a materialised view only if the numbers demand it.
6. **OpenAPI** generated from the API, with TypeScript types generated from it, instead of hand-written types.
7. **A sync service prototype:** outbox and idempotent batch apply between one facility stack and national, with tests that drop, replay and reorder batches. It is the biggest risk in Section A, so it deserves early proof.

## Use of AI

See [declaration.md](declaration.md).
