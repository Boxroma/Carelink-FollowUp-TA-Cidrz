interface Props {
  page: number
  pageSize: number
  total: number
  onPageChange: (page: number) => void
}

// Previous / Next buttons and a "Showing 51–100 of 576" summary.
// The summary is a live region, so a screen reader announces the new range
// after the page changes. Buttons are disabled at the ends of the list.
export function Pagination({ page, pageSize, total, onPageChange }: Props) {
  const lastPage = Math.max(1, Math.ceil(total / pageSize))
  const first = total === 0 ? 0 : (page - 1) * pageSize + 1
  const last = Math.min(page * pageSize, total)

  return (
    <nav aria-label="Pages of the follow-up list" className="pagination">
      <button type="button" onClick={() => onPageChange(page - 1)} disabled={page <= 1}>
        Previous page
      </button>
      <p aria-live="polite">
        Showing {first}–{last} of {total} (page {page} of {lastPage})
      </p>
      <button type="button" onClick={() => onPageChange(page + 1)} disabled={page >= lastPage}>
        Next page
      </button>
    </nav>
  )
}
