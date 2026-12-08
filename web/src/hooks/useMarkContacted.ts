// Records "patient contacted" from the screen, one patient at a time, and
// tracks each row's save state so the table can show "Saving…" or an error.

import { useState } from 'react'
import { ApiError, markContacted } from '../api/followUpService'
import type { FollowUpItem } from '../api/types'

// Save state for one patient's row. Rows with nothing in progress have no entry.
export interface ContactState {
  // The Idempotency-Key for this contact. It is kept until the save succeeds,
  // so pressing "Try again" after a timeout re-sends the SAME key and the API
  // records the contact once, even if the first attempt actually got through.
  idempotencyKey: string
  saving: boolean
  error: string | null
}

export function useMarkContacted(token: string, onSaved: (item: FollowUpItem) => void) {
  const [contacts, setContacts] = useState<Record<string, ContactState>>({})

  function update(patientId: string, change: ContactState | null) {
    setContacts((current) => {
      const next = { ...current }
      if (change) next[patientId] = change
      else delete next[patientId]
      return next
    })
  }

  async function markAsContacted(item: FollowUpItem) {
    // Reuse the key from a failed attempt; otherwise this is a new contact.
    // crypto.randomUUID needs a secure context (https or localhost), which CareLink always is.
    const idempotencyKey = contacts[item.id]?.idempotencyKey ?? crypto.randomUUID()
    update(item.id, { idempotencyKey, saving: true, error: null })

    try {
      await markContacted(token, item.id, idempotencyKey)
      update(item.id, null) // done: the next contact for this patient gets a new key
      onSaved(item)
    } catch (error) {
      const message = error instanceof ApiError ? error.message : 'The contact could not be saved.'
      update(item.id, { idempotencyKey, saving: false, error: message })
    }
  }

  return { contacts, markAsContacted }
}
