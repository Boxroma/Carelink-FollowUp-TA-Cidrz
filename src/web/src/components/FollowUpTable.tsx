import type { FollowUpItem, SortOrder } from '../api/types'
import { describeDaysOverdue, formatDate, formatDateTime } from '../format'
import type { ContactState } from '../hooks/useMarkContacted'
import { StatusBadge } from './StatusBadge'

interface Props {
  items: FollowUpItem[]
  facilityName: string
  sort: SortOrder
  // Only passed for users who may record contacts (clinicians); without it the
  // "Mark contacted" column is not shown at all.
  onMarkContacted?: (item: FollowUpItem) => void
  contacts?: Record<string, ContactState>
}

// The list itself, as a real <table>: screen readers can move by row and
// column and hear each cell's header. Purely presentational: it gets data
// through props and never calls the API.
//
// On narrow screens the CSS shows each row as a card. Changing a table's CSS
// display makes some browsers forget it is a table, so the table roles are
// also written out explicitly (role="row", role="cell", ...). data-label gives
// each cell the column name to show on the card.
export function FollowUpTable({ items, facilityName, sort, onMarkContacted, contacts = {} }: Props) {
  return (
    <table className="follow-up-table" role="table">
      <caption>Patients needing follow-up at {facilityName}</caption>
      <thead role="rowgroup">
        <tr role="row">
          <th scope="col" role="columnheader">Patient</th>
          <th scope="col" role="columnheader">Status</th>
          {/* aria-sort tells assistive technology which column the list is sorted by. */}
          <th
            scope="col"
            role="columnheader"
            aria-sort={sort === 'days_overdue_desc' ? 'descending' : 'ascending'}
          >
            Days overdue
          </th>
          <th scope="col" role="columnheader">Appointment</th>
          <th scope="col" role="columnheader">Phone</th>
          <th scope="col" role="columnheader">Last contact</th>
          {onMarkContacted && <th scope="col" role="columnheader">Action</th>}
        </tr>
      </thead>
      <tbody role="rowgroup">
        {items.map((p) => (
          // The patient id is the key, never the array index, so React keeps
          // each row tied to the right patient when the list changes.
          <tr key={p.id} role="row">
            <th scope="row" role="rowheader">
              <span className="patient-name">
                {p.first_name} {p.last_name}
              </span>
              <span className="patient-number"> {p.patient_number}</span>
            </th>
            <td role="cell" data-label="Status">
              <StatusBadge status={p.follow_up_status} />
            </td>
            <td role="cell" data-label="Days overdue" className="nowrap">
              {describeDaysOverdue(p.days_overdue)}
            </td>
            <td role="cell" data-label="Appointment" className="nowrap">
              {formatDate(p.appointment_date)}
            </td>
            <td role="cell" data-label="Phone" className="nowrap">
              {p.phone_number ?? <span className="muted">No phone</span>}
            </td>
            <td role="cell" data-label="Last contact">
              {p.last_contact_attempt ? (
                formatDateTime(p.last_contact_attempt)
              ) : (
                <span className="muted">Not contacted</span>
              )}
            </td>
            {onMarkContacted && (
              <td role="cell" className="action-cell">
                <ContactButton item={p} state={contacts[p.id]} onClick={() => onMarkContacted(p)} />
              </td>
            )}
          </tr>
        ))}
      </tbody>
    </table>
  )
}

// One row's "Mark contacted" button and, if saving failed, the reason.
// The patient's name is in hidden text, so a screen reader hears "Mark contacted,
// Chipo Mwale" rather than a list of identical buttons. aria-describedby ties the
// error message to the button that failed.
function ContactButton({ item, state, onClick }: { item: FollowUpItem; state?: ContactState; onClick: () => void }) {
  const errorId = `contact-error-${item.id}`
  return (
    <>
      {/* aria-disabled rather than disabled: a disabled button can drop keyboard
          focus while it saves. Clicks are simply ignored until the save finishes. */}
      <button
        type="button"
        className="button-secondary"
        onClick={() => !state?.saving && onClick()}
        aria-disabled={state?.saving || undefined}
        aria-describedby={state?.error ? errorId : undefined}
      >
        {state?.saving ? 'Saving…' : state?.error ? 'Try again' : 'Mark contacted'}
        <span className="visually-hidden">: {item.first_name} {item.last_name}</span>
      </button>
      {state?.error && (
        <p id={errorId} role="alert" className="field-error">
          Not saved: {state.error}
        </p>
      )}
    </>
  )
}
