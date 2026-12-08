import { STATUS_LABELS, type FollowUpStatus } from '../api/types'

// A distinct shape per status, so the status is never conveyed by colour alone.
// The shape is decoration (aria-hidden); the visible word is what is read out.
const STATUS_ICONS: Record<FollowUpStatus, string> = {
  due_soon: '○',
  missed: '◐',
  overdue: '●',
}

export function StatusBadge({ status }: { status: FollowUpStatus }) {
  return (
    <span className={`status status-${status}`}>
      <span aria-hidden="true">{STATUS_ICONS[status]} </span>
      {STATUS_LABELS[status]}
    </span>
  )
}
