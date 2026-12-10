# Briefing: new mandatory reporting field

**Decision needed:** how to deploy the Ministry's new reporting field to all 1,500 facilities.

## The issue

The Ministry wants the field live everywhere within two weeks; engineering estimates six. The field is small, but it needs three larger pieces of work:

1. **Changing the database at every facility.** All 1,500 facility databases must be updated without losing records.
2. **Changing how facilities send data to the national server.** Older clinic software cannot read the new format, so any facility not yet upgraded would stop sending data, and national figures would silently go out of date.
3. **A security review of a new connection to an outside system.** Unreviewed, it is an untested route into patient data.

## The risk

Rushing all three to 1,500 sites at once could:
- stop facilities sending data;
- corrupt records at some sites;
- open a security gap around patient information.

Each is far harder to undo than a late report.

## Options

**A. Everything, everywhere, in two weeks.**
- *Gain:* meets the date.
- *Consequences:* no time to test or review security. A fault would reach every clinic at once, and fixing it could take longer than the four weeks saved.

**B. Everything, done properly, in six weeks.**
- *Gain:* lowest risk, done once.
- *Consequences:* misses the Ministry's date with nothing to show.

**C. Phased (recommended).**
- *Weeks 1–2:*
  - The field goes live on the national system.
  - A pilot group of facilities is upgraded and starts collecting it.
  - The security review runs alongside; the outside connection opens only after it passes.
- *Weeks 3–6:* remaining facilities upgrade in waves, each checked before the next. Older software keeps working until every site has moved.
- *Consequences:*
  - The Ministry sees real data on its date.
  - First reports cover only the pilot facilities; full coverage takes six weeks.
  - Supporting old and new software side by side adds some engineering work.

## Recommendation

**Option C.** It meets the Ministry's date with working data, protects patient information and clinic operations, and reaches every facility in the six weeks engineering already needs.

**We ask the Ministry to:**
- agree that the first report covers the pilot facilities;
- name a contact for weekly progress updates.
