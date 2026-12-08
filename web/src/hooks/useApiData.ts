// A small hook that loads data from the service layer and tracks its state,
// so screens can show loading, error (with retry) and the data itself.

import { useCallback, useEffect, useState } from 'react'
import { ApiError } from '../api/followUpService'

// Exactly one of these at a time: the screen can't show a spinner and an error together.
// While loading, `previous` holds the last data that did load (or null), so a
// screen can keep showing it instead of blanking out. That keeps keyboard focus
// on the button that was pressed (e.g. "Next page") instead of losing it.
export type LoadState<T> =
  | { kind: 'loading'; previous: T | null }
  | { kind: 'error'; error: ApiError }
  | { kind: 'loaded'; data: T }

// Runs load() and re-runs it whenever `key` changes. `key` is a string built
// from everything the request depends on (token, filters, page...), so the hook
// doesn't depend on the identity of the load function.
export function useApiData<T>(load: () => Promise<T>, key: string) {
  const [state, setState] = useState<LoadState<T>>({ kind: 'loading', previous: null })
  // Bumping this number re-runs the effect: that is what "retry" does.
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    // If the inputs change (or the component unmounts) before this request
    // finishes, its result is ignored, so an old, slow response can never
    // overwrite a newer one.
    let stale = false

    // Show "loading" straight away, keeping whatever was on screen before.
    // oxlint-disable-next-line react/set-state-in-effect -- the request starts here, so this is when loading begins
    setState((current) => ({
      kind: 'loading',
      previous: current.kind === 'loaded' ? current.data : current.kind === 'loading' ? current.previous : null,
    }))

    load()
      .then((data) => {
        if (!stale) setState({ kind: 'loaded', data })
      })
      .catch((error: unknown) => {
        if (stale) return
        const apiError = error instanceof ApiError
          ? error
          : new ApiError(0, 'UNKNOWN', 'Something went wrong. Please try again.')
        setState({ kind: 'error', error: apiError })
      })

    return () => {
      stale = true
    }
    // load is deliberately left out: `key` says when the request must change.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, attempt])

  const retry = useCallback(() => setAttempt((n) => n + 1), [])

  return { state, retry }
}
