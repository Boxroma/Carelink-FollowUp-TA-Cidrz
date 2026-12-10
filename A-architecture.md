# A. Architecture: CareLink Follow-Up

**In short:** ~400 well-connected facilities use national services directly; ~1,100 intermittent or offline facilities run a **facility stack** (the same services in facility mode, on their existing CareLink server) that works offline and syncs append-only events when connected.

```mermaid
flowchart LR
  subgraph WC["Well-connected facility (~400)"]
    B1["Browser: React app<br/>read-only cache + queued contacts"]
  end

  subgraph FS["Facility stack (~1,100 intermittent / offline sites)"]
    B2["Clinic PCs (browser, LAN)"]
    FGW["Gateway + local sign-in<br/>(synced staff accounts)"]
    FSV["Services: patients, visits,<br/>follow-up, sync"]
    FDB[("Postgres<br/>own patients")]
    FOB["Outbox -> local broker"]
    FAG["Deployment agent"]
    FTEL["Telemetry: OTel, Prometheus,<br/>Grafana clinic dashboard"]
    B2 --> FGW --> FSV --> FDB
    FSV --> FOB
  end

  subgraph NAT["National, in-country data centre (+ DR site)"]
    GW["API gateway"]
    KC["Keycloak (OIDC)"]
    NSV["Services: patients, visits,<br/>follow-up, sync"]
    BUS["Message broker (events)"]
    INT["Integration services<br/>lab inbox, reporting outbox"]
    NDB[("Postgres + replica<br/>all facilities")]
    REL["Release registry +<br/>rollout dashboard"]
    NTEL["National telemetry"]
    GW --> NSV --> NDB
    NSV <--> BUS <--> INT
  end

  B1 -- "HTTPS REST /api/v1" --> GW
  B1 -. "sign-in" .-> KC
  FOB -- "event batches, idempotent<br/>(push and pull by cursor)" --> GW
  KC -. "staff accounts + roles" .-> FGW
  REL -. "signed images" .-> FAG
  FAG -. "progress, health" .-> REL
  FTEL -. "metrics when online" .-> NTEL
  INT <-- "FHIR results" --> LAB["Laboratory system"]
  INT -- "aggregates (DHIS2-style)" --> REP["National reporting platform"]
```

## 1. Components and communication

- **One codebase, two deployment profiles.** The same images run nationally and at facilities; configuration enables facility mode (local database, sync, local sign-in). The follow-up rule exists once.
- **Services**, each owning its data:
  - patient registry
  - visits
  - follow-up (the built slice)
  - sync
  - lab integration and reporting integration
- **Browser to services:** REST/JSON through a gateway (the Section B React client).
- **Service to service:** events. Each service writes its change and an event (`VisitRecorded`, `ContactAttemptRecorded`) in one transaction (transactional outbox), then publishes it to a broker. No shared tables.

## 2. Data: facility, national, reconciliation

- **At the facility:** full records for the facility's own patients in local Postgres, shared by every PC on the LAN.
- **Nationally:** every facility's records, for district and national views, reporting and patients who move.
- **Reconciliation:**
  - Clinical facts (visits, contact attempts) are **append-only events** with client-generated UUIDs, so replaying them is harmless and they never conflict.
  - The facility pushes its outbox in order; national applies each event once (by event id). The facility then pulls events meant for it (lab results, transfers, corrections) from its cursor.
  - Edits to shared fields (phone, address) carry their base version. Different fields merge; if the same field changed nationally, the edit goes to a **review queue** at the patient's facility (D2); nothing is silently overwritten.

## 3. API and integrations

- **Versioned REST** (`/api/v1`; the slice keeps the contract's `/api/follow-up`), OpenAPI contracts, backward compatible for a release because facilities upgrade in waves.
- **Sync API:** idempotent event batches, the same mechanism as the built `Idempotency-Key`.
- **Laboratory:** FHIR results enter the lab integration service's inbox, deduplicated by lab id, and reach the patient's facility on its next sync.
- **Reporting:** aggregates computed nationally, pushed on a schedule from an outbox (DHIS2-style). Retries and a dead-letter queue mean partner outages never block clinics.

## 4. Authentication and authorisation

- **Sign-in:** in-country Keycloak issues OIDC tokens with role, `facility_id` and `district_id`; every service checks them.
- **The four groups:**
  - **Clinician:** reads and writes for their own facility.
  - **Facility administrator:** manages local staff, the conflict queue and stack health.
  - **District officer:** reads the facilities in their district.
  - **National user:** aggregates; reading identifiable records is audited.
- **Offline:** each facility stack holds a synced copy of its staff (hashed credentials, roles) and signs short-lived local tokens. Offline sign-in needs an account synced within **7 days**; revocations apply on the next sync; national re-checks every replicated write.

## 5. Client behaviour when offline for days

- **Facility-stack clinics** keep full read and write over the LAN; a banner shows *"Last sent to national: Tuesday 14:02, 23 records waiting."*
- **Well-connected clinics** that lose their link get a read-only cached list, with contact attempts queued under idempotency keys. Repeated outages move a facility to a facility stack.

## 6. Monitoring, in clinic terms

| A clinic would ask | Measured as |
|---|---|
| "Can we open the follow-up list?" | 95th-percentile load time under 2 s; error rate, per facility |
| "Is our data reaching national?" | time since last successful sync; events waiting (alert after 24 h) |
| "Are lab results coming in?" | inbox lag; dead-letter count |
| "Did today's update break anything?" | errors by version and facility during each rollout wave |
| "Is our server OK?" | heartbeat, disk, age of last backup |
| "Is anything waiting for us?" | open items in the conflict review queue |

Each facility runs **local telemetry** (OpenTelemetry, Prometheus, Grafana): one clinic dashboard for trained staff at first, expandable; metrics reach national when online.

## 7. Deployment, data in-country

- **National:** the government's in-country data centre plus a disaster-recovery site; containers on VMs; Postgres with a streaming replica; encrypted backups. Nothing leaves the country, telemetry included.
- **Facilities:** a Dockerised stack on the existing CareLink server. A deployment agent pulls **signed** releases and reports each step to a national rollout dashboard.
- **Phasing (9 engineers, 9 months):** first go-live ships only follow-up, sync and sign-in at pilot sites; more services split out once facility-server memory and support load are measured.
- **Releases:** blue-green nationally; facilities in waves (5 pilots, 10%, all), outside clinic hours; feature flags; expand-then-contract migrations so versions coexist; automatic rollback on failed health checks.

## 8. Three largest technical risks

1. **Sync bugs corrupt or duplicate clinical records.** Idempotent apply of append-only events; nightly per-facility reconciliation counts; automated tests that drop, replay and reorder batches; pilot sites first.
2. **Operating ~1,100 facility stacks** (updates, backups, security, memory on old servers). Signed pull-based updates with progress tracking; national backup and heartbeat checks; full-disk encryption and remote revocation; a short runbook and trained staff; phased services (section 7).
3. **A slow list on old PCs and large facilities.** Database filtering and paging (built); a "latest visit" index; load tests at 10,000+ patients per facility; testing on a real 4 GB clinic PC.

## Trade-offs

1. **Facility stack, not a browser-only offline app.** Facilities must run for days offline with every PC seeing the same records. Per-PC browser caches can't share changes during an outage and spread sensitive data across shared machines. *Cost:* operating ~1,100 stacks (risk 2).
2. **Append-only events with human review, not last-write-wins.** PC clocks drift, and silently overwriting a central correction is unacceptable for clinical data; events also give an audit trail. *Cost:* staff time on a conflict queue.
3. **Outbox integration, not point-to-point calls.** A lab or reporting outage never blocks a clinic, and failures are visible. *Cost:* eventual consistency (results arrive minutes later) and a broker to run.
