// The follow-up list screen. This container owns the screen's state (who is
// signed in, the filters, the page) and uses the hooks to load data. The
// components it renders only display what they are given.

import { useState } from 'react'
import type { FollowUpQuery, FollowUpStatus, SortOrder } from './api/types'
import { DEV_USERS } from './auth/devUsers'
import { ErrorMessage } from './components/ErrorMessage'
import { FilterBar } from './components/FilterBar'
import { FollowUpTable } from './components/FollowUpTable'
import { Pagination } from './components/Pagination'
import { useFacilities, useFollowUpList } from './hooks/useFollowUpList'

const PAGE_SIZE = 50

export function FollowUpScreen() {
  const [token, setToken] = useState(DEV_USERS[0].token)
  const [chosenFacilityId, setChosenFacilityId] = useState('')
  const [statuses, setStatuses] = useState<FollowUpStatus[]>([])
  const [sort, setSort] = useState<SortOrder>('days_overdue_desc')
  const [page, setPage] = useState(1)

  const facilities = useFacilities(token)

  // The facility actually shown: the one chosen, if this user may see it,
  // otherwise the first in their list. Worked out on each render, so switching
  // user can never leave a facility selected that the new user can't view.
  const facilityList = facilities.state.kind === 'loaded' ? facilities.state.data : []
  const facility = facilityList.find((f) => f.facility_id === chosenFacilityId) ?? facilityList[0]

  const query: FollowUpQuery | null = facility
    ? { facilityId: facility.facility_id, statuses, sort, page, pageSize: PAGE_SIZE }
    : null
  const list = useFollowUpList(token, query)

  // Any change to who is signed in or to a filter starts again from page 1.
  function changeAndResetPage<T>(set: (value: T) => void) {
    return (value: T) => {
      set(value)
      setPage(1)
    }
  }

  return (
    <main className="screen">
      <h1>Follow-up list</h1>

      <FilterBar
        users={DEV_USERS}
        token={token}
        onTokenChange={changeAndResetPage(setToken)}
        facilities={facilities.state}
        facilityId={facility?.facility_id ?? ''}
        onFacilityChange={changeAndResetPage(setChosenFacilityId)}
        onRetryFacilities={facilities.retry}
        statuses={statuses}
        onStatusesChange={changeAndResetPage(setStatuses)}
        sort={sort}
        onSortChange={changeAndResetPage(setSort)}
      />

      <section aria-labelledby="results-heading" className="results">
        <h2 id="results-heading">Patients</h2>
        {renderResults()}
      </section>
    </main>
  )

  // One of: loading, error with retry, empty, or the table with paging.
  // Loading and empty use role="status" so screen readers announce them politely.
  function renderResults() {
    // The facility field shows that error and its retry button.
    if (facilities.state.kind === 'error') {
      return <p>The follow-up list will load once the facilities have loaded.</p>
    }
    if (list.state.kind === 'error') {
      return <ErrorMessage error={list.state.error} onRetry={list.retry} />
    }

    // While a new page or filter loads, keep the previous results on screen
    // (marked busy) so the button just pressed stays in place and keeps focus.
    const loading = list.state.kind === 'loading'
    const data = list.state.kind === 'loaded' ? list.state.data : list.state.previous

    // Nothing to show yet: facilities still loading, or the very first list request.
    if (!facility || !data) {
      return <p role="status">Loading the follow-up list…</p>
    }
    if (data.items.length === 0) {
      return loading
        ? <p role="status">Loading the follow-up list…</p>
        : <p role="status">No patients need follow-up with these filters.</p>
    }

    return (
      <>
        {loading && <p role="status">Loading the follow-up list…</p>}
        {/* aria-busy tells assistive technology this content is about to be replaced. */}
        <div aria-busy={loading} className={loading ? 'busy' : undefined}>
          <FollowUpTable items={data.items} facilityName={facility.name} sort={sort} />
          <Pagination page={page} pageSize={data.page_size} total={data.total} onPageChange={setPage} />
        </div>
      </>
    )
  }
}
