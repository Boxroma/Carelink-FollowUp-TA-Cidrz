# D. Resilience, offline and data integrity

Builds on [A-architecture.md](A-architecture.md): facilities with unreliable internet run a **facility server** that saves work locally and syncs to national later.

## D1. Duplicate submissions

### 1. How the API makes a repeated request safe

**In short:** every record gets a unique id when it is saved, so the server recognises one it has already received.

- **New records** (patient, visit, contact attempt) get a UUID when the clinician presses Save. A new id is saved; a known id with the same details gets "already saved"; a known id with *different* details is refused (409).
- **Changes** (for example, a new phone number) carry an **idempotency key**; the server remembers each key's result, so a change is never applied twice.
- **Batches are answered record by record** (*saved*, *already saved*, *rejected*), so a batch cut off by a timeout can be resent in full.
- **Already built** for "Mark contacted", with tests.
- **Two people registering the same patient** get different ids, so registration shows staff any existing matches (name, date of birth, sex) before saving.

### 2. What the client must do

- Create the id **when the clinician saves**, store it with the queued record, and **reuse it on every retry**.
- **Send in order** per patient (patient before visits), backing off between retries; treat *already saved* as success and send a 409 to staff for review.
- Remove a record from the queue only once the server has accepted or rejected it.

### 3. How long the server keeps this information

- **Record ids are kept forever** (they are part of the records).
- **Idempotency keys are kept for 90 days,** far longer than any outage, then deleted nightly.
- After that a repeat can't be spotted, so every change carries the time it was made, and the server **refuses changes older than 80 days**, sending them to the facility's review list.

### 4. Cleaning up the duplicates already in the database

1. **Stop new duplicates first** by releasing the safe API and client.
2. **Duplicate visits:** a job marks visits for the same patient with the same date, type and next appointment, saved minutes apart, as **suspected duplicates**. Facility staff confirm each; a confirmed duplicate is **cancelled, never deleted**, recording who confirmed it and which visit was kept.
3. **Duplicate patients are never merged automatically,** because a wrong merge mixes two people's medical histories. A records officer checks each likely pair. **Merging links rather than deletes:** the duplicate points to the record kept, its visits move across, and both records stay. Every merge is logged, can be undone, and is passed to the lab and reporting systems.

## D2. Working through an outage

### Question 3: Monday offline edit, Tuesday central change, Wednesday reconnect

**In short:** nothing is overwritten without a person deciding. Changes that don't clash are combined automatically.

**What happens:** Monday's offline edit (say, a phone number) records which version it started from. On Wednesday national compares it with Tuesday's change **field by field**:

- **Different fields:** both are kept, automatically.
- **The same field:** Tuesday's value stays for now; Monday's is held as a **conflict** for the facility to resolve.
- **Clinical records never conflict:** a visit recorded on Monday is simply added.

**What the user sees:** the field marked **"pending review"**; the clinician who made the edit sees both values, who made each and when.

**Who decides:** the patient's own facility: a clinician for clinical details, the facility administrator for personal details such as phone and address. The decision and both values are recorded; no distant team decides about a patient it has never seen.

### Question 4: Protecting sensitive data on a shared clinic computer

**In short:** keep patient data off shared computers, and lock down what must be there.

- **Patient data stays on the facility server,** reached over an encrypted connection; its disk and backups are encrypted, and it can be shut off remotely if stolen.
- **Every member of staff has their own account,** never a shared login. The screen locks after 5 idle minutes (PIN to unlock), signing out clears the browser, and every record opened is logged.
- **At well-connected sites, the browser keeps an offline copy of the follow-up list only,** encrypted with a key from the user's PIN and deleted after 7 days.

**What I refuse to store on clinic computers:**

- Any patient data in the browser where there is a facility server.
- National ID, diagnoses, HIV status, test results or clinical notes in any offline copy.
- Passwords, or sign-in tokens the next user could read (tokens stay in memory; the PIN unlocks the offline copy, never the server).
- Exports of patient lists to USB sticks or files.
