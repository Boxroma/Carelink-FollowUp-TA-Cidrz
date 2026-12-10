# C. Code review

**Ranking:** *critical* exposes or loses patient data, or stops clinic work, when shipped; *major* gives wrong results or outages under real use; *minor* slows the team or invites later bugs.

## C1: back-end service (`PatientService`)

| # | Problem | Practical risk in a clinic | Rank |
|---|---|---|---|
| 1 | **SQL injection** in all three queries | Searching `') OR 1=1 --` returns every patient nationally; worse input alters or deletes records. A note with an apostrophe fails to save. | Critical |
| 2 | **Hard-coded `sa` password** | Anyone with the code has full admin rights to the national database; rotating it needs a release. | Critical |
| 3 | **SaveEncounter swallows exceptions**; two writes, no transaction | The clinician thinks the visit was saved when it wasn't; half-writes leave `last_visit_date` wrong. | Critical |
| 4 | **Caller supplies `facility` and `userRole`**; `"system"` bypasses all | Anyone can read any facility's patients by changing a parameter. | Critical |
| 5 | **Logs a patient's name and national ID** | Identifiable health data in widely readable logs: a legal breach. | Critical |
| 6 | Connections and readers **never disposed** | The pool runs out at the weekday-morning peak: an outage. | Major |
| 7 | `DueForFollowUp` makes **one query per patient** (N+1) | Thousands of queries per large facility; the list times out. | Major |
| 8 | `DueForFollowUp` **logic wrong:** any visit, not the latest; duplicates; server-local `DateTime.Now` | Patients who came back stay listed, appear several times, and are a day off. | Major |
| 9 | `SELECT *`, no paging; empty `q` returns the whole facility | Slow on old PCs; more personal data sent than needed. | Major |
| 10 | Dates as locale strings; back-dated visits overwrite a newer `last_visit_date` | Wrong dates per server settings; "last visit" goes backwards. | Major |
| 11 | Static configuration, no dependency injection | Untestable; can't vary per environment. | Minor |

**Must fix before merge:** 1, 2 and 3. Numbers 4 and 5 next, in the same sprint.

## C2: front-end component (`FollowUpList`)

| # | Problem | Practical risk in a clinic | Rank |
|---|---|---|---|
| 1 | **Polls the full list every 3 s** (no dependency list, so the timer restarts each render) | 20 full downloads a minute per screen: overloads the API at peak, uses up clinic bandwidth, freezes 4 GB PCs. | Critical |
| 2 | **Unreliable contact recording:** fire-and-forget POST, no body, auth or error handling; mutates `p.contacted`, so nothing re-renders; double clicks record twice | Failures look like successes, so a patient may never be traced; duplicates distort the record. | Critical |
| 3 | **Inaccessible:** clickable `div`, unlabelled input, colour-only status | Keyboard-only staff can't record contacts; status invisible to screen readers. | Critical |
| 4 | **No error handling; wrong contract** (`facility=`, response treated as an array, no `r.ok` check) | Fails against the real API; a stuck spinner or stale list looks like "nobody overdue". | Major |
| 5 | Sort mutates state in place | Stale order on screen. | Major |
| 6 | Index as row key while the list re-sorts | Row state attaches to the wrong patient. | Major |
| 7 | Hard-coded `FAC-0101`; whole list filtered in the browser | Wrong facility; 10,000 rows in memory. | Major |
| 8 | No cancellation on facility change | An old response overwrites the new list. | Minor |
| 9 | `any` everywhere; `fetch` in the component | Type errors in production; untestable. | Minor |

**Must fix before merge:** 1, 2 and 3.

## Refactor: C1

**Why C1:** its worst problems put every patient record at risk or lose clinical data silently, and it matches my back-end stack. C2's fixes are what the Section B screen already does: a service layer, a loading hook, accessible markup, an idempotent contact button.

**Changed:** parameterised SQL; the connection string from configuration with a least-privilege account (rotate the old `sa` password); both writes in one transaction, with failures reaching the caller; `using` closes connections. **Left alone and marked in comments:** authorisation (4), the log line (5), `DueForFollowUp` (7, 8), to keep the change small and reviewable.

```csharp
public class PatientService
{
    // FIX (2): no credentials in code. The connection string comes from configuration
    // (an environment variable or secret store in production) and names a
    // least-privilege account that can only read and write CareLink tables, never 'sa'.
    // The leaked 'sa' password must be rotated now, whatever happens to this change.
    private readonly string _connString;

    public PatientService(IConfiguration config)
    {
        _connString = config.GetConnectionString("CareLink")
            ?? throw new InvalidOperationException("Connection string 'CareLink' is not configured.");
    }

    public List<Patient> Search(string q, string facility, string userRole)
    {
        // `using` closes the connection, command and reader even when something fails,
        // so connections go back to the pool instead of leaking (finding 6).
        using var conn = new SqlConnection(_connString);
        conn.Open();

        // FIX (1): values travel as parameters, never inside the SQL text, so nothing
        // a user types can change the query. (A '%' typed in q acts as a wildcard: harmless.)
        using var cmd = new SqlCommand(
            "SELECT * FROM patient WHERE facility_id = @facility " +
            "AND (first_name LIKE @pattern OR last_name LIKE @pattern)", conn);
        cmd.Parameters.Add("@facility", SqlDbType.VarChar, 20).Value = facility;
        cmd.Parameters.Add("@pattern", SqlDbType.NVarChar, 102).Value = "%" + q + "%";

        using var reader = cmd.ExecuteReader();
        var results = new List<Patient>();
        while (reader.Read()) { results.Add(Map(reader)); }

        // NOT FIXED HERE (finding 5, critical): this logs a patient's name and national ID.
        // NOT FIXED HERE (finding 4, critical): facility and userRole should come from the
        // signed-in user's token, not from the caller.
        Log.Info("search by " + userRole + " q=" + q + " first=" +
                 (results.Count > 0 ? results[0].NationalId : ""));
        return results;
    }

    public void SaveEncounter(Encounter e)
    {
        using var conn = new SqlConnection(_connString);
        conn.Open();

        // FIX (3): both writes succeed together or not at all. If anything throws,
        // the transaction is disposed without Commit, which rolls it back, and the
        // exception reaches the caller, which tells the clinician the visit was NOT saved.
        // No more catch-and-ignore.
        using var tx = conn.BeginTransaction();

        using (var insert = new SqlCommand(
            "INSERT INTO encounter (patient_id, visit_date, notes) " +
            "VALUES (@patientId, @visitDate, @notes)", conn, tx))
        {
            insert.Parameters.Add("@patientId", SqlDbType.Int).Value = e.PatientId;
            insert.Parameters.Add("@visitDate", SqlDbType.Date).Value = e.VisitDate;   // a real date, not a formatted string
            insert.Parameters.Add("@notes", SqlDbType.NVarChar, -1).Value = (object?)e.Notes ?? DBNull.Value;
            insert.ExecuteNonQuery();
        }

        using (var update = new SqlCommand(
            "UPDATE patient SET last_visit_date = @visitDate WHERE id = @patientId", conn, tx))
        {
            update.Parameters.Add("@patientId", SqlDbType.Int).Value = e.PatientId;
            update.Parameters.Add("@visitDate", SqlDbType.Date).Value = e.VisitDate;
            // An unknown patient is an error, not a silent no-op.
            if (update.ExecuteNonQuery() != 1)
                throw new InvalidOperationException($"Patient {e.PatientId} was not found; encounter not saved.");
        }

        tx.Commit();
    }

    // NOT FIXED HERE (findings 7 and 8, major): one query per patient, checks any visit
    // rather than the latest, and uses server-local time. Replace with one SQL query
    // like the one in src/api/.../FollowUpRepository.cs.
    public List<Patient> DueForFollowUp(string facility) { /* unchanged */ }
}
```
