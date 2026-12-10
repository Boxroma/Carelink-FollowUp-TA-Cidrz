import { STATUS_LABELS, type FollowUpStatus } from '../api/types'

// A distinct shape per status, so the status is never conveyed by colour alone:
// an empty ring (due soon), a half-filled ring (missed), a solid dot (overdue).
// Drawn as tiny inline SVGs: no icon font or image to download, and they take
// their colour from the text around them (currentColor).
// The shape is decoration (aria-hidden); the visible word is what is read out.
export function StatusIcon({ status }: { status: FollowUpStatus }) {
  return (
    <svg className="status-icon" viewBox="0 0 12 12" width="12" height="12" aria-hidden="true" focusable="false">
      {status === 'overdue' ? (
        <circle cx="6" cy="6" r="5" fill="currentColor" />
      ) : (
        <circle cx="6" cy="6" r="4.25" fill="none" stroke="currentColor" strokeWidth="1.5" />
      )}
      {/* Missed: fill the right half of the ring. */}
      {status === 'missed' && <path d="M6 1.75 A4.25 4.25 0 0 1 6 10.25 Z" fill="currentColor" />}
    </svg>
  )
}

// The status as a tinted pill: shape + word, coloured per status.
export function StatusBadge({ status }: { status: FollowUpStatus }) {
  return (
    <span className={`status status-${status}`}>
      <StatusIcon status={status} />
      {STATUS_LABELS[status]}
    </span>
  )
}
