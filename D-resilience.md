# D. Resilience, offline and data integrity

This builds on the architecture in [A-architecture.md](A-architecture.md). Intermittent and offline facilities run a facility stack whose **sync agent** replays queued events to national. Well-connected facilities use national directly, with a small browser queue for contact attempts.

## D1. Duplicate submissions

### 1. Making a replayed operation safe

- **Every create carries an id made by the client** (a UUID), generated when the clinician saves: patient, visit, contact attempt.
  - If the id doesn't exist, the server inserts the record.
  - If it exists with the same content, the server returns the original success without a second row.
  - If it exists with different content, the server returns **409**.

  Replaying a create can therefore never make a second record.
- **Every other action** (for example, changing a phone number) carries an `Idempotency-Key`. The server stores the key with the user, a hash of the request and the response.
  - Same key, same request: the stored response comes back.
  - Same key, different request: 409.
- **Sync batches are processed item by item.** Each item is reported as *applied*, *already applied* or *rejected*, so a batch cut off by a timeout can be resent whole and only the missing items take effect.
- **The built slice does this already** for `POST /api/follow-up/{id}/contacted`: the `Idempotency-Key` becomes the contact attempt's id. The tests show that a replay records it once and that a reused key with a different body gets 409.
- **Preventing new human duplicates.** Creating a patient whose name, date of birth and sex match an existing patient at the same facility returns a "possible duplicate" answer listing the candidates. Staff choose the existing patient or confirm a new one. This stops the case idempotency can't catch: the same person registered twice by two people.

### 2. What the client must do

Here the "client" means the sync agent on a facility stack, or the browser queue at a well-connected site.

- **Create the id or key when the action happens,** not when it is sent, and store it durably with the queued action (in the facility outbox table, or IndexedDB in the browser).
- **Reuse the same id or key on every retry.** Never generate a new one for the same action.
- **Send in order per patient,** so a patient is created before their visits. Treat *already applied* as success.
- **On a timeout or network error,** retry with backoff and the same key.
- **On 409,** stop retrying that item and move it to a review list. A key reused for different content is a bug, not something to retry.
- **Remove an action from the queue** only after a definite answer: success or rejection.

### 3. How long the state is kept, and what happens after

- **Record ids are kept forever,** because they are the records themselves. Creates stay safe to replay indefinitely.
- **Other idempotency keys are kept 90 days,** well beyond the longest realistic offline queue (outages last days; offline sign-in lapses after 7). A nightly job deletes older keys.
- **After that,** the server can no longer recognise a replay. So each queued action carries the time it was created, and the server **refuses non-create actions older than 80 days** (a safety margin inside the 90). These return 409 `STALE_OPERATION` and go to the facility's review list rather than being applied. An old, forgotten queue can't quietly re-apply changes.

### 4. The duplicates already in the database

1. **Stop new ones first:** deploy the replay-safe API and client before cleaning up.
2. **Duplicate visits.**
   - A job finds visits with the same patient, date, type and next appointment, created within a short window of each other (the replay pattern). It marks the later one **"suspected duplicate"**.
   - Facility staff confirm each one in a short list. A confirmed duplicate is **voided, never deleted**: it stays in the record with a reason, who confirmed it and a link to the visit kept.
   - Voided visits drop out of the follow-up rule and of reports. A real second visit on the same day stays, because a person looked at it.
3. **Duplicate patients** are clinical records, so they are **never merged automatically.**
   - Matching scores candidate pairs on name, date of birth, sex, phone, facility, and records created close together.
   - A records officer at the facility reviews each pair against the paper file or the patient.
   - **A merge links, it doesn't delete.** The duplicate is marked as merged into a surviving record, its visits and contact attempts are re-pointed to the survivor, and both records are kept.
   - Every merge is audited and can be undone, because a wrong merge mixes two people's histories.
   - A `PatientMerged` event tells the lab and reporting integrations to use the surviving id.
4. **Track it to zero:** a per-facility count of suspected duplicates on the national dashboard, reviewed weekly until it reaches zero.

## D2. Working through an outage

### Question 3: Monday offline edit, Tuesday central change, Wednesday reconnect

**What happens:**

- **Monday:** the clinician's edit (say, the patient's phone number) is saved on the facility server, and queued as an event recording the version it was based on (v3).
- **Tuesday:** national changes the same patient (now v4).
- **Wednesday:** the sync agent sends Monday's event. National sees it was based on v3, not v4, and compares **field by field**:
  - **Different fields changed** (Monday the phone, Tuesday the address): both apply automatically, giving v5, which flows back to the facility. Nobody is interrupted.
  - **The same field changed:** national keeps Tuesday's value for now and records Monday's as a **pending conflict**, which flows back to the facility.
  - **Clinical events never conflict.** A visit recorded on Monday is simply added, whatever else changed.

**What the user sees:**

- The patient record shows the current central value with a **"pending review"** marker.
- The clinician who made Monday's edit sees *"Your change to phone number conflicts with a change made centrally on Tuesday."* Both values are shown side by side, with who made each change and when.

**Who decides:**

- The patient's facility, by role: **clinical fields** go to a clinician, **demographic fields** to the facility administrator. The person who made the edit sees it first.
- The decision is audited along with both values. Nothing is overwritten silently, and no central team decides about a patient it has never seen.

### Question 4: Protecting data on a shared clinic computer

**How it is protected:**

- **Data lives on the facility server, not on clinic PCs.** Browsers on the LAN read and write through the server over TLS.
- **The facility server** uses full-disk encryption, sits in a locked room where possible, and makes encrypted backups to national. It can be revoked remotely if stolen.
- **Every user has their own account:** no shared logins.
  - The screen locks after 5 minutes idle (staff work between patients) and unlocks with a short PIN.
  - Signing out clears everything held in memory.
  - Every view of a patient record is audited.
- **The read-only cache at well-connected sites** holds only the follow-up list's fields. It is encrypted with a key kept in memory for the session, and wiped on sign-out and after 7 days. API responses are otherwise sent with `Cache-Control: no-store`.

**What I refuse to store at all:**

- **Any patient data in the browser on facility-stack PCs.** They have a server; nothing is cached.
- **Sensitive fields in any browser cache:** no national ID, diagnoses, HIV status, test results or clinical notes.
- **Tokens or passwords in `localStorage`,** where a script or the next user could read them. Tokens stay in memory.
- **Exports of patient lists** to USB sticks or local files from the module.
