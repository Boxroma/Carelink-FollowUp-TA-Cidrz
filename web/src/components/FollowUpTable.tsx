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
export function FollowUpTable({ items, facilityName, sort, onMarkContacted, contacts = {} }: Props) {
  return (
    <table className="follow-up-table">
      <caption>Patients needing follow-up at {facilityName}</caption>
      <thead>
        <tr>
          <th scope="col">Patient</th>
          <th scope="col">Status</th>
          {/* aria-sort tells assistive technology which column the list is sorted by. */}
          <th scope="col" aria-sort={sort === 'days_overdue_desc' ? 'descending' : 'ascending'}>
            Days overdue
          </th>
          <th scope="col">Appointment</th>
          <th scope="col">Phone</th>
          <th scope="col">Last contact</th>
          {onMarkContacted && <th scope="col">Action</th>}
        </tr>
      </thead>
      <tbody>
        {items.map((p) => (
          // The patient id is the key, never the array index, so React keeps
          // each row tied to the right patient when the list changes.
          <tr key={p.id}>
            <th scope="row">
              {p.first_name} {p.last_name}
              <span className="hint"> {p.patient_number}</span>
            </th>
            <td>
              <StatusBadge status={p.follow_up_status} />
            </td>
            <td>{describeDaysOverdue(p.days_overdue)}</td>
            <td>{formatDate(p.appointment_date)}</td>
            <td>{p.phone_number ?? 'No phone'}</td>
            <td>{p.last_contact_attempt ? formatDateTime(p.last_contact_attempt) : 'Not contacted'}</td>
            {onMarkContacted && (
              <td>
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
