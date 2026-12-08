import type { FollowUpItem, SortOrder } from '../api/types'
import { describeDaysOverdue, formatDate, formatDateTime } from '../format'
import { StatusBadge } from './StatusBadge'

interface Props {
  items: FollowUpItem[]
  facilityName: string
  sort: SortOrder
}

// The list itself, as a real <table>: screen readers can move by row and
// column and hear each cell's header. Purely presentational: it gets data
// through props and never calls the API.
export function FollowUpTable({ items, facilityName, sort }: Props) {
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
          </tr>
        ))}
      </tbody>
    </table>
  )
}
