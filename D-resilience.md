# D. Resilience, offline and data integrity

This builds on [A-architecture.md](A-architecture.md). Facilities with unreliable internet run a **facility server** that saves work locally and sends it to national when the connection returns. At well-connected facilities, the browser queues contact attempts if the link drops.

## D1. Duplicate submissions

### 1. How the API makes a repeated request safe

**In short:** every record gets a unique id when it is saved, so the server recognises one it has already received.

- **New records.** Each new patient, visit or contact attempt gets a unique id (a UUID) when the clinician presses Save. The server saves a new id; for a known id with the same details it replies "already saved" without a second copy; for a known id with *different* details it refuses (error 409).
- **Changes** (for example, a new phone number) carry an **idempotency key**: a unique id for that change. The server remembers each key and its result, so a repeated change is not applied twice.
- **Batches are checked record by record** (*saved*, *already saved* or *rejected*), so a batch cut off by a timeout can be sent again in full.
- **Already built:** "Mark contacted" works this way; the tests show a repeated contact is recorded once.
- **Two people registering the same patient** get different ids, so the check above can't catch it. When a new patient matches an existing one (same name, date of birth and sex), staff are shown the matches and choose the existing patient or confirm a new one.

### 2. What the client must do

- Create the id **when the clinician saves**, and store it with the queued record so it survives a restart.
- **Use the same id on every retry;** never create a new one.
- **Send in order** for each patient (the patient before their visits), and treat *already saved* as success.
- After a timeout, wait a little longer before each retry.
- On a 409 error, stop and put the record on a list for staff to review.
- Remove a record from the queue only once the server has clearly accepted or rejected it.

### 3. How long the server keeps this information

- **Record ids are kept forever,** because they are part of the records, so a repeated new record is always recognised.
- **Idempotency keys are kept for 90 days,** far longer than any realistic outage; a nightly job deletes older ones.
- A deleted key can't spot a repeat, so every change carries the time it was made, and the server **refuses changes older than 80 days**, sending them to the facility's review list.

### 4. Cleaning up the duplicates already in the database

1. **Stop new duplicates first** by releasing the safe API and client.
2. **Duplicate visits.**
   - A job finds visits for the same patient with the same date, type and next appointment, saved minutes apart (the pattern a repeated send leaves), and marks the later one a **suspected duplicate**.
   - Facility staff confirm each one.
   - A confirmed duplicate is **cancelled, never deleted:** it records why, who confirmed it and which visit was kept, and stops counting in the follow-up list and reports.
3. **Duplicate patients are never merged automatically,** because a wrong merge mixes two people's medical histories.
   - The system lists likely pairs (name, date of birth, sex, phone, facility, created close together), and a records officer checks each pair.
   - **Merging links the records rather than deleting one:** the duplicate points to the record kept, its visits and contact attempts move across, and both records stay.
   - Every merge is logged and can be undone. The lab and reporting systems are told which record to use.
4. **Follow progress:** each facility's number of suspected duplicates is reviewed weekly until it reaches zero.

## D2. Working through an outage

### Question 3: Monday offline edit, Tuesday central change, Wednesday reconnect

**In short:** nothing is overwritten without a person deciding. Changes that don't clash are combined automatically.

**What happens:**

- **Monday:** offline, a clinician changes the patient's phone number. The facility server saves the change and notes which version of the record it started from.
- **Tuesday:** someone at national changes the same patient's record.
- **Wednesday:** Monday's change reaches national, which sees the record has changed since and compares the two changes **field by field**:
  - **Different fields** (Monday the phone number, Tuesday the address): both are kept, and the combined record goes back to the facility. Nobody is interrupted.
  - **The same field:** Tuesday's value stays for now, and Monday's is held as a **conflict** for the facility to resolve.
  - **Clinical records never conflict:** a visit recorded on Monday is simply added.

**What the user sees:** the record shows the current value marked **"pending review"**. The clinician who made the edit sees: *"Your change to phone number conflicts with a change made centrally on Tuesday."* Both values are shown side by side, with who made each change and when.

**Who decides:** the patient's own facility. A clinician decides clinical details, and the facility administrator decides personal details such as phone number and address. The decision and both values are recorded. No distant team decides about a patient it has never seen.

### Question 4: Protecting sensitive data on a shared clinic computer

**In short:** keep patient data off shared computers wherever possible, and lock down what must be there.

**How it is protected:**

- **Patient data stays on the facility server, not on the clinic computers.** Browsers reach it over an encrypted connection on the clinic network.
- **The facility server's disk is encrypted;** it backs up, encrypted, to national, and can be shut off remotely if stolen.
- **Every member of staff has their own account,** never a shared login.
  - The screen locks after 5 idle minutes and unlocks with a PIN.
  - Signing out clears everything the browser was holding.
  - Every time someone opens a patient record, it is logged.
- **At well-connected sites, the browser keeps an offline copy of the follow-up list,** holding only what the list shows. It is encrypted with a key made from the user's PIN, so it survives a power cut but stays locked until that user unlocks it, and is deleted after 7 days. The browser stores nothing else.

**What I refuse to store on clinic computers at all:**

- Any patient data in the browser at facilities that have a facility server.
- Highly sensitive details in any offline copy: national ID, diagnoses, HIV status, test results, clinical notes.
- Passwords, or sign-in tokens in browser storage that the next user could read. Tokens are kept in memory only. Offline, the PIN unlocks the offline copy, never the server.
- Exports of patient lists to USB sticks or files.
