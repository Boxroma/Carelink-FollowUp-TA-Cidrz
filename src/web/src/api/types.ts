// Types for the CareLink Follow-Up API. They mirror the JSON the .NET API
// returns (snake_case), so a response can be used as-is without renaming fields.

export type FollowUpStatus = 'due_soon' | 'missed' | 'overdue'

export const ALL_STATUSES: FollowUpStatus[] = ['due_soon', 'missed', 'overdue']

// The words shown on screen. The same words as the API, as the brief requires.
export const STATUS_LABELS: Record<FollowUpStatus, string> = {
  due_soon: 'Due soon',
  missed: 'Missed',
  overdue: 'Overdue',
}

export type SortOrder = 'days_overdue_desc' | 'days_overdue_asc'

// One patient on the follow-up list (GET /api/follow-up -> items[]).
export interface FollowUpItem {
  id: string // patient id; also used for POST /api/follow-up/{id}/contacted
  patient_number: string
  first_name: string
  last_name: string
  facility_id: string
  facility_name: string
  appointment_date: string // calendar date, "YYYY-MM-DD"
  days_overdue: number // negative while the appointment is still ahead
  follow_up_status: FollowUpStatus
  phone_number: string | null
  last_contact_attempt: string | null // UTC timestamp, e.g. "2026-09-29T09:14:00Z"
}

// One page of the follow-up list.
export interface FollowUpPage {
  page: number
  page_size: number
  total: number
  items: FollowUpItem[]
}

// What the screen asks for. Turned into query-string parameters by the service.
export interface FollowUpQuery {
  facilityId: string
  statuses: FollowUpStatus[] // empty means all three
  sort: SortOrder
  page: number
  pageSize: number
}

// GET /api/facilities -> one entry per facility the caller may read.
export interface Facility {
  facility_id: string
  name: string
  district: string
}

// The API's error body: { "error": { "code", "message", "correlation_id" } }
export interface ApiErrorEnvelope {
  error: {
    code: string
    message: string
    correlation_id: string
  }
}
