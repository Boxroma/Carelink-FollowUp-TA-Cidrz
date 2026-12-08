import type { ApiError } from '../api/followUpService'

interface Props {
  error: ApiError
  onRetry: () => void
}

// Shown when the follow-up list can't load. role="alert" makes screen readers
// announce it straight away. The Retry button is a real <button>, so it can be
// reached with Tab and pressed with Enter or Space.
export function ErrorMessage({ error, onRetry }: Props) {
  return (
    <div role="alert" className="error">
      <p>
        <strong>The follow-up list could not be loaded.</strong> {error.message}
      </p>
      {error.correlationId && (
        <p className="hint">If this keeps happening, report reference {error.correlationId}.</p>
      )}
      <button type="button" onClick={onRetry}>
        Try again
      </button>
    </div>
  )
}
