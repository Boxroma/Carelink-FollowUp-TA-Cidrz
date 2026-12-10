# F. My first 90 days

**The two changes I would push for first:**

1. **Every change goes through one gate: pull request, review, CI with tests we trust.** No direct production fixes; emergencies use the same fast pipeline. Flaky tests are quarantined; every defect fix adds a test. *Why:* it tackles the weekly regressions and untraceable server edits together, with no freeze.
2. **Automated, smaller, frequent releases** with a scripted deploy, a small pilot group first, and one-step rollback. *Why:* three-day releases plus hotfixes make every release risky; routine small releases change how programme teams see us.

**What I do myself:**
- Weeks 1–2: listen and measure, with every engineer, QA, the analyst and programme leads.
- Build the CI gate and deploy script with the two engineers who fix production directly: they become allies, not offenders.
- Fix defects myself, each with a regression test.

**Days 30–90:**
- Fortnightly triage with the business analyst and programme leads turns 300 items into a ranked top 30; about 20% of each sprint goes to technical debt.
- Generate API docs from code (OpenAPI) in CI.

**Standards, review and mentoring:**
- A one-page standard written together in weeks 2–3; formatters and linters in CI police style, so reviews discuss design and risk.
- Small reviews, turned around within a day; juniors pair on reviews with a senior. I explain why, not just what.
- Weekly pairing with each junior on real tickets; a fortnightly 1:1 on what they want to learn.

**How I behave:**
Calm and blameless about past defects, open about priorities, honest about dates. No rewrites from scratch, no "engineering versus programme" blame.
