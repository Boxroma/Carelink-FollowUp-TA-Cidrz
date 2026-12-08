// The service layer: the ONLY place in the screen that calls fetch.
// Components and hooks call these functions and get typed data back, or an
// ApiError they can show to the user. Nothing here knows about React.

import type { ApiErrorEnvelope, Facility, FollowUpPage, FollowUpQuery } from './types'

// A failed API call, in one shape whatever went wrong.
export class ApiError extends Error {
  // HTTP status, or 0 when no response came back at all (offline, API down).
  status: number
  // The API's error code (e.g. "FORBIDDEN"), or "NETWORK_ERROR" / "BAD_RESPONSE".
  code: string
  // Quote this when reporting a problem; it links the screen error to the server logs.
  correlationId: string | null

  constructor(status: number, code: string, message: string, correlationId: string | null = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.correlationId = correlationId
  }
}

const CANNOT_REACH = 'Cannot reach CareLink. Check the connection and try again.'

// Sends one request and returns the parsed JSON body (or undefined for 204).
// Every request carries the bearer token. Errors are always thrown as ApiError.
async function request<T>(path: string, token: string, init: RequestInit = {}): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, {
      ...init,
      headers: {
        Accept: 'application/json',
        Authorization: `Bearer ${token}`,
        ...init.headers,
      },
    })
  } catch {
    // fetch only throws when no response came back at all.
    throw new ApiError(0, 'NETWORK_ERROR', CANNOT_REACH)
  }

  if (response.ok) {
    if (response.status === 204) return undefined as T
    return (await response.json()) as T
  }

  // Use the API's own error message when the body has the standard shape.
  const body = await response.json().catch(() => null) as ApiErrorEnvelope | null
  if (body?.error) {
    throw new ApiError(response.status, body.error.code, body.error.message, body.error.correlation_id)
  }
  // 502/503/504 without our error body come from a proxy or gateway in front of
  // the API: for the user that is the same as the API being unreachable.
  if ([502, 503, 504].includes(response.status)) {
    throw new ApiError(response.status, 'NETWORK_ERROR', CANNOT_REACH)
  }
  throw new ApiError(response.status, 'BAD_RESPONSE', `CareLink returned an unexpected error (${response.status}).`)
}

// GET /api/facilities: the facilities the signed-in user may view.
export function getFacilities(token: string): Promise<Facility[]> {
  return request<Facility[]>('/api/facilities', token)
}

// GET /api/follow-up: one page of the follow-up list.
export function getFollowUpList(token: string, query: FollowUpQuery): Promise<FollowUpPage> {
  const params = new URLSearchParams({
    facility_id: query.facilityId,
    sort: query.sort,
    page: String(query.page),
    page_size: String(query.pageSize),
  })
  // No status filter means "all three", which is also the API's default.
  if (query.statuses.length > 0) params.set('status', query.statuses.join(','))

  return request<FollowUpPage>(`/api/follow-up?${params}`, token)
}

// POST /api/follow-up/{id}/contacted: record that the patient was contacted.
// idempotencyKey must stay the same when the same contact is retried, so a
// retry after a timeout can never record the contact twice.
export function markContacted(
  token: string,
  patientId: string,
  idempotencyKey: string,
  contactedAt: Date = new Date(),
): Promise<void> {
  return request<void>(`/api/follow-up/${encodeURIComponent(patientId)}/contacted`, token, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      'Idempotency-Key': idempotencyKey,
    },
    body: JSON.stringify({ contacted_at: contactedAt.toISOString() }),
  })
}
