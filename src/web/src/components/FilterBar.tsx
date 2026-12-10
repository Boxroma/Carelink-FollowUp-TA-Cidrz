import { ALL_STATUSES, STATUS_LABELS, type Facility, type FollowUpStatus, type SortOrder } from '../api/types'
import type { LoadState } from '../hooks/useApiData'
import { StatusIcon } from './StatusBadge'

interface Props {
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
      <div className="field field-facility">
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

      {/* Real checkboxes, styled as chips. The legend's second half is a hint,
          shown lighter but still part of the group's name for screen readers. */}
      <fieldset className="field status-filter">
        <legend>
          Status <span className="hint">(none ticked shows all)</span>
        </legend>
        <div className="chips">
          {ALL_STATUSES.map((status) => (
            <label key={status} className={`chip chip-${status}`}>
              <input
                type="checkbox"
                checked={props.statuses.includes(status)}
                onChange={(e) => toggleStatus(status, e.target.checked)}
              />
              <StatusIcon status={status} />
              {STATUS_LABELS[status]}
            </label>
          ))}
        </div>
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
