import { ALL_STATUSES, STATUS_LABELS, type Facility, type FollowUpStatus, type SortOrder } from '../api/types'
import type { DevUser } from '../auth/devUsers'
import type { LoadState } from '../hooks/useApiData'

interface Props {
  users: DevUser[]
  token: string
  onTokenChange: (token: string) => void
  facilities: LoadState<Facility[]>
  facilityId: string
  onFacilityChange: (facilityId: string) => void
  onRetryFacilities: () => void
  statuses: FollowUpStatus[]
  onStatusesChange: (statuses: FollowUpStatus[]) => void
  sort: SortOrder
  onSortChange: (sort: SortOrder) => void
}

// The controls above the list. Every control has a visible <label> (or a
// <fieldset> with a <legend> for the group of checkboxes), and changes apply
// immediately, so there is no submit button to find.
export function FilterBar(props: Props) {
  const { facilities } = props
  const facilityError = facilities.kind === 'error' ? facilities.error.message : null

  function toggleStatus(status: FollowUpStatus, checked: boolean) {
    const next = checked ? [...props.statuses, status] : props.statuses.filter((s) => s !== status)
    // Keep the API's order (due_soon, missed, overdue) whatever order they were ticked in.
    props.onStatusesChange(ALL_STATUSES.filter((s) => next.includes(s)))
  }

  return (
    <form className="filters" onSubmit={(e) => e.preventDefault()}>
      <div className="field">
        <label htmlFor="signed-in-as">Signed in as (development only)</label>
        <select id="signed-in-as" value={props.token} onChange={(e) => props.onTokenChange(e.target.value)}>
          {props.users.map((u) => (
            <option key={u.token} value={u.token}>
              {u.label}
            </option>
          ))}
        </select>
      </div>

      <div className="field">
        <label htmlFor="facility">Facility</label>
        {/* If the facility list fails to load, the error is tied to this field:
            aria-invalid marks it, aria-describedby makes screen readers read the message with it. */}
        <select
          id="facility"
          value={props.facilityId}
          onChange={(e) => props.onFacilityChange(e.target.value)}
          disabled={facilities.kind !== 'loaded'}
          aria-invalid={facilityError ? true : undefined}
          aria-describedby={facilityError ? 'facility-error' : undefined}
        >
          {facilities.kind === 'loading' && <option value="">Loading facilities…</option>}
          {facilities.kind === 'error' && <option value="">Facilities unavailable</option>}
          {facilities.kind === 'loaded' &&
            facilities.data.map((f) => (
              <option key={f.facility_id} value={f.facility_id}>
                {f.name} ({f.facility_id})
              </option>
            ))}
        </select>
        {facilityError && (
          <p id="facility-error" role="alert" className="field-error">
            Could not load facilities: {facilityError}{' '}
            <button type="button" onClick={props.onRetryFacilities}>
              Try again
            </button>
          </p>
        )}
      </div>

      <fieldset className="field">
        <legend>Status (none ticked shows all)</legend>
        {ALL_STATUSES.map((status) => (
          <label key={status} className="checkbox">
            <input
              type="checkbox"
              checked={props.statuses.includes(status)}
              onChange={(e) => toggleStatus(status, e.target.checked)}
            />
            {STATUS_LABELS[status]}
          </label>
        ))}
      </fieldset>

      <div className="field">
        <label htmlFor="sort">Sort by days overdue</label>
        <select id="sort" value={props.sort} onChange={(e) => props.onSortChange(e.target.value as SortOrder)}>
          <option value="days_overdue_desc">Most overdue first</option>
          <option value="days_overdue_asc">Least overdue first</option>
        </select>
      </div>
    </form>
  )
}
