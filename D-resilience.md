# D. Resilience, offline and data integrity

This builds on [A-architecture.md](A-architecture.md). Offline-prone facilities run a facility stack whose **sync agent** replays queued events to national. Well-connected facilities have a small browser queue for contact attempts.

## D1. Duplicate submissions

### 1. Making a replayed operation safe

- **Creates carry a client-generated UUID** (patient, visit, contact attempt), made when the clinician saves.
  - An unknown id is inserted.
  - A known id with the same content returns the original success, with no second row.
  - A known id with different content returns **409**.
- **Other actions** (e.g. changing a phone number) carry an `Idempotency-Key`. The server stores the key with the user, a request hash and the response. Same key and request: the stored response comes back. Different request: 409.
- **Sync batches are processed item by item.** Each item is reported as *applied*, *already applied* or *rejected*, so a batch cut off by a timeout can be resent whole.
- **Already built** for `POST /api/follow-up/{id}/contacted`: the key becomes the contact attempt's id, and the tests prove a replay records it once.
- **Human duplicates.** Creating a patient matching an existing one at the facility (name, date of birth, sex) returns "possible duplicate" with candidates; staff pick the existing patient or confirm a new one.

### 2. What the client must do

- Create the id or key **when the action happens**, and store it durably with the queued action (in the facility outbox table, or IndexedDB in the browser).
- **Reuse it on every retry**; never regenerate it.
- Send **in order per patient** (the patient before their visits), and treat *already applied* as success.
- Retry timeouts with backoff and the same key. On **409**, stop and move the item to a review list.
- Remove an action from the queue only after a definite answer.

### 3. How long the state is kept

- **Record ids are kept forever,** because they are the records, so creates stay safe indefinitely.
- **Other keys are kept 90 days,** far beyond realistic outages; a nightly job deletes older ones.
- Because an expired key can't be recognised, each action carries its creation time. The server **refuses non-create actions older than 80 days** with 409 `STALE_OPERATION`, sending them to the facility's review list instead of applying them.

### 4. The duplicates already in the database

1. **Stop new ones first:** deploy the replay-safe API and client.
2. **Visits.**
   - A job flags visits with the same patient, date, type and next appointment, created minutes apart (the replay pattern), as **"suspected duplicate"**.
   - Facility staff confirm each one.
   - Confirmed duplicates are **voided, never deleted**: they keep a reason, the confirmer and a link to the kept visit, and drop out of the follow-up rule and reports.
3. **Patients are never merged automatically.**
   - Matching scores candidate pairs (name, date of birth, sex, phone, facility, created close together), and a records officer reviews each pair.
   - **A merge links:** the duplicate points to a surviving record, its visits and contacts are re-pointed to the survivor, and both records are kept.
   - Every merge is audited and reversible. A `PatientMerged` event updates the lab and reporting integrations.
4. **Track it to zero:** a per-facility count of suspected duplicates, reviewed weekly.

## D2. Working through an outage

### Question 3: Monday edit, Tuesday central change, Wednesday reconnect

**What happens:**

- **Monday:** the edit (say, the phone number) is saved on the facility server and queued with the version it was based on (v3).
- **Tuesday:** national changes the same patient (now v4).
- **Wednesday:** national receives the event, sees it was based on v3, and compares **field by field**:
  - **Different fields** (Monday the phone, Tuesday the address): both apply, and v5 flows back. Nobody is interrupted.
  - **The same field:** Tuesday's value stands for now, and Monday's becomes a **pending conflict** sent back to the facility.
  - **Clinical events never conflict:** Monday's visit is simply added.

**What the user sees:** the record shows the central value marked **"pending review"**. The clinician who made the edit sees *"Your change to phone number conflicts with a change made centrally on Tuesday,"* with both values side by side and who made each change and when.

**Who decides:** the patient's facility, by role. Clinical fields go to a clinician; demographic fields go to the facility administrator. The decision and both values are audited. Nothing is overwritten silently, and no distant team decides about a patient it hasn't seen.

### Question 4: Protecting data on a shared clinic computer

**How it is protected:**

- **Data lives on the facility server, not on PCs.** Browsers use it over TLS on the LAN.
- **The facility server** has full-disk encryption, makes encrypted backups to national, and can be revoked remotely.
- **Every user has their own account.**
  - The screen locks after 5 idle minutes and unlocks with a PIN.
  - Signing out clears memory.
  - Every view of a patient record is audited.
- **The read-only cache at well-connected sites** holds only the list's fields. It is encrypted with a key derived from the user's PIN (WebCrypto), so it survives a power cut but stays locked until that user unlocks it; it is wiped after 7 days. Other responses use `Cache-Control: no-store`.

**What I refuse to store at all:**

- Any patient data in the browser on facility-stack PCs.
- Sensitive fields in any browser cache: national ID, diagnoses, HIV status, test results, clinical notes.
- Tokens or passwords in `localStorage`. Tokens stay in memory; offline, the PIN unlocks only the cache, never the API.
- Exports of patient lists to USB or local files.
