// Hooks the follow-up screen uses to load its data. Thin wrappers around
// useApiData that say what to load and which inputs trigger a reload.

import { getFacilities, getFollowUpList } from '../api/followUpService'
import type { Facility, FollowUpPage, FollowUpQuery } from '../api/types'
import { useApiData } from './useApiData'

// The facilities the signed-in user may view. Reloads when the user changes.
export function useFacilities(token: string) {
  return useApiData<Facility[]>(() => getFacilities(token), token)
}

// One page of the follow-up list. Reloads when the user, a filter, the sort or
// the page changes. With no facility chosen yet there is nothing to load.
export function useFollowUpList(token: string, query: FollowUpQuery | null) {
  const key = query
    ? [token, query.facilityId, query.statuses.join(','), query.sort, query.page, query.pageSize].join('|')
    : `${token}|no-facility`

  return useApiData<FollowUpPage | null>(
    () => (query ? getFollowUpList(token, query) : Promise.resolve(null)),
    key,
  )
}
