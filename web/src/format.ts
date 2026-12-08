// Formatting helpers for dates and "days overdue", kept out of the components
// so the wording is consistent everywhere and easy to change.

// "2026-09-05" -> "5 Sep 2026". The API sends calendar dates with no time, so
// they are read as UTC midnight and shown in UTC, which avoids shifting a day.
export function formatDate(isoDate: string): string {
  return new Date(`${isoDate}T00:00:00Z`).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  })
}

// A UTC timestamp shown as date and time in CAT, the clinics' own time zone.
export function formatDateTime(isoTimestamp: string): string {
  return new Date(isoTimestamp).toLocaleString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    timeZone: 'Africa/Lusaka',
  })
}

// days_overdue as words: 8 -> "8 days overdue", 0 -> "Due today", -3 -> "Due in 3 days".
export function describeDaysOverdue(days: number): string {
  if (days === 0) return 'Due today'
  if (days < 0) return days === -1 ? 'Due tomorrow' : `Due in ${-days} days`
  return days === 1 ? '1 day overdue' : `${days} days overdue`
}
