-- Seed data for local development and load testing. ALL DATA IS INVENTED.
--
-- Usage (see scripts/seed.sh):
--   psql -v patients=10000 -v visits=40000 -f seed.sql
--
-- 1. Wipes the four tables.
-- 2. Loads the starter data from the candidate pack (section 15.4), so the
--    worked examples (R = 2026-10-06) can be checked by hand.
-- 3. Generates :patients patients spread over 10 facilities (at full volume,
--    about 10,000 each, like the largest real clinics), and :visits visits
--    spread evenly over them, dated in the 12 months before today (CAT).
--
-- setseed makes the generated data the same on every run.

\set ON_ERROR_STOP on

BEGIN;

TRUNCATE contact_attempt, visit, patient, facility;

SELECT setseed(0.42);

-- ---------------------------------------------------------------------------
-- Starter data (candidate pack 15.4)
-- ---------------------------------------------------------------------------

INSERT INTO facility (id, name, district) VALUES
  ('FAC-0101', 'Mwansa Urban Clinic',         'Mwansa'),
  ('FAC-0207', 'Kalemba Rural Health Centre', 'Kalemba'),
  ('FAC-0312', 'Chembe District Hospital',    'Chembe');

INSERT INTO patient (id, facility_id, patient_number, first_name, last_name, date_of_birth, sex, phone_number) VALUES
  (gen_random_uuid(), 'FAC-0101', '0101-000471', 'Thandiwe', 'Banda', '1991-03-14', 'female', '+260970000471'),
  (gen_random_uuid(), 'FAC-0101', '0101-000472', 'Mulenga',  'Phiri', '1978-11-02', 'male',   NULL),
  (gen_random_uuid(), 'FAC-0101', '0101-000473', 'Chanda',   'Mwale', '1986-05-30', 'female', '+260971000473'),
  (gen_random_uuid(), 'FAC-0101', '0101-000474', 'Bwalya',   'Mumba', '1969-01-19', 'male',   '+260972000474'),
  (gen_random_uuid(), 'FAC-0101', '0101-000476', 'Musonda',  'Lungu', '2001-08-07', 'female', '+260973000476'),
  (gen_random_uuid(), 'FAC-0207', '0207-000018', 'Chipo',    'Zulu',  '2015-07-23', 'female', '+260960000018');

INSERT INTO visit (id, patient_id, visit_date, next_appointment_date, visit_type)
SELECT gen_random_uuid(), p.id, v.visit_date::date, v.next_appointment_date::date, v.visit_type
FROM (VALUES
  ('0101-000471', '2026-07-02', '2026-08-02', 'routine'),
  ('0101-000471', '2026-08-05', '2026-09-05', 'follow_up'),
  ('0101-000472', '2026-08-20', '2026-09-10', 'routine'),
  ('0101-000473', '2026-08-28', '2026-09-28', 'routine'),
  ('0101-000474', '2026-09-01', '2026-09-29', 'follow_up'),
  ('0101-000476', '2026-09-15', '2026-10-06', 'routine'),
  ('0207-000018', '2026-09-28', NULL,         'unscheduled')
) AS v (patient_number, visit_date, next_appointment_date, visit_type)
JOIN patient p ON p.patient_number = v.patient_number;

INSERT INTO contact_attempt (id, patient_id, contacted_at, note, recorded_by)
SELECT gen_random_uuid(), p.id, '2026-09-29T09:14:00Z',
       'Home visit by community health worker; patient not at home', 'chw.fac0101'
FROM patient p WHERE p.patient_number = '0101-000472';

-- ---------------------------------------------------------------------------
-- Generated data
-- ---------------------------------------------------------------------------

-- 7 more invented facilities, so 10 in total.
INSERT INTO facility (id, name, district)
SELECT 'FAC-' || lpad((400 + n)::text, 4, '0'),
       'Generated Health Centre ' || n,
       'District ' || ((n % 5) + 1)
FROM generate_series(1, 7) AS n;

-- Patients, assigned round-robin to the 10 facilities. Generated patient
-- numbers start at 001000 so they never clash with the starter patients.
CREATE TEMP TABLE gen_patient AS
SELECT n,
       gen_random_uuid() AS id,
       f.id              AS facility_id
FROM generate_series(1, :patients) AS n
JOIN (SELECT id, row_number() OVER (ORDER BY id) - 1 AS slot FROM facility) f
  ON f.slot = (n % 10);

INSERT INTO patient (id, facility_id, patient_number, first_name, last_name, date_of_birth, sex, phone_number)
SELECT g.id,
       g.facility_id,
       substr(g.facility_id, 5) || '-' || lpad((999 + g.n)::text, 6, '0'),
       (ARRAY['Thandiwe','Mulenga','Chanda','Bwalya','Musonda','Chipo','Mutale','Natasha','Kondwani','Mwila'])[1 + floor(random() * 10)::int],
       (ARRAY['Banda','Phiri','Mwale','Mumba','Lungu','Zulu','Tembo','Daka','Sakala','Mbewe'])[1 + floor(random() * 10)::int],
       DATE '1950-01-01' + floor(random() * 25000)::int,
       (ARRAY['female','male','other'])[1 + floor(random() * 2.02)::int],   -- about 1% 'other'
       CASE WHEN random() < 0.7 THEN '+26097' || lpad(floor(random() * 10000000)::text, 7, '0') END
FROM gen_patient g;

-- Visits: visit i belongs to patient ((i - 1) % patients) + 1, so they are
-- spread evenly. Dates fall in the 365 days up to today in CAT. About 10%
-- set no next appointment; the rest book one 7 to 90 days after the visit.
-- created_at is set inside the visit day so same-day ties have a real order.
WITH today AS (SELECT (now() AT TIME ZONE 'Africa/Lusaka')::date AS d),
gen AS (
  SELECT g.id AS patient_id,
         (SELECT d FROM today) - floor(random() * 365)::int AS visit_date,
         random() AS r
  FROM generate_series(1, :visits) AS i
  JOIN gen_patient g ON g.n = ((i - 1) % :patients) + 1
)
INSERT INTO visit (id, patient_id, visit_date, next_appointment_date, visit_type, created_at)
SELECT gen_random_uuid(),
       patient_id,
       visit_date,
       CASE WHEN r < 0.1 THEN NULL ELSE visit_date + 7 + floor(random() * 84)::int END,
       (ARRAY['routine','follow_up','unscheduled'])[1 + floor(random() * 3)::int],
       visit_date + make_interval(mins => 420 + floor(random() * 600)::int)   -- 07:00 to 17:00
FROM gen;

-- A few contact attempts for about 5% of generated patients.
INSERT INTO contact_attempt (id, patient_id, contacted_at, note, recorded_by)
SELECT gen_random_uuid(), g.id, now() - make_interval(days => floor(random() * 30)::int),
       NULL, 'seed.script'
FROM gen_patient g
WHERE random() < 0.05;

COMMIT;

ANALYZE;

SELECT (SELECT count(*) FROM facility)        AS facilities,
       (SELECT count(*) FROM patient)         AS patients,
       (SELECT count(*) FROM visit)           AS visits,
       (SELECT count(*) FROM contact_attempt) AS contact_attempts;
