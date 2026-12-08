// Tests for the screen's loading, empty and error states: what a clinic sees
// while the list loads, when nobody needs follow-up, and when the network or
// the API fails. The service layer is replaced with fakes at its module
// boundary, so these tests check the screen's behaviour without a running API.

import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, getFacilities, getFollowUpList } from './api/followUpService'
import type { Facility, FollowUpItem, FollowUpPage } from './api/types'
import { FollowUpScreen } from './FollowUpScreen'

// Replace the API calls with test doubles; keep the real ApiError class.
vi.mock('./api/followUpService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('./api/followUpService')>()),
  getFacilities: vi.fn(),
  getFollowUpList: vi.fn(),
  markContacted: vi.fn(),
}))

const facility: Facility = { facility_id: 'FAC-0101', name: 'Mwansa Urban Clinic', district: 'Mwansa' }

const patient: FollowUpItem = {
  id: 'p-1',
  patient_number: '0101-000471',
  first_name: 'Thandiwe',
  last_name: 'Banda',
  facility_id: 'FAC-0101',
  facility_name: 'Mwansa Urban Clinic',
  appointment_date: '2026-09-05',
  days_overdue: 31,
  follow_up_status: 'overdue',
  phone_number: '+260970000471',
  last_contact_attempt: null,
}

function pageOf(items: FollowUpItem[]): FollowUpPage {
  return { page: 1, page_size: 50, total: items.length, items }
}

const networkError = new ApiError(0, 'NETWORK_ERROR', 'Cannot reach CareLink. Check the connection and try again.')

beforeEach(() => {
  vi.mocked(getFacilities).mockReset().mockResolvedValue([facility])
  vi.mocked(getFollowUpList).mockReset()
})

describe('FollowUpScreen states', () => {
  it('shows a loading message while the list is loading', async () => {
    // A request that never finishes keeps the screen in its loading state.
    vi.mocked(getFollowUpList).mockReturnValue(new Promise(() => {}))

    render(<FollowUpScreen />)

    // role="status" makes screen readers announce it without interrupting.
    expect(await screen.findByText(/Loading the follow-up list/)).toHaveAttribute('role', 'status')
  })

  it('shows an empty message when nobody needs follow-up', async () => {
    vi.mocked(getFollowUpList).mockResolvedValue(pageOf([]))

    render(<FollowUpScreen />)

    expect(await screen.findByText('No patients need follow-up with these filters.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows the patients when the list loads, with status as a word', async () => {
    vi.mocked(getFollowUpList).mockResolvedValue(pageOf([patient]))

    render(<FollowUpScreen />)

    const table = await screen.findByRole('table', { name: /Mwansa Urban Clinic/ })
    expect(table).toHaveTextContent('Thandiwe Banda')
    expect(table).toHaveTextContent('Overdue')
  })

  it('announces an error and recovers when the user presses Try again', async () => {
    // First call fails (API down), the retry succeeds.
    vi.mocked(getFollowUpList).mockRejectedValueOnce(networkError).mockResolvedValueOnce(pageOf([patient]))
    const user = userEvent.setup()

    render(<FollowUpScreen />)

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Cannot reach CareLink')

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table')).toHaveTextContent('Thandiwe Banda')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('ties a facility loading error to the facility field', async () => {
    vi.mocked(getFacilities).mockRejectedValue(networkError)

    render(<FollowUpScreen />)

    // The error is announced and read out together with the Facility field.
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Could not load facilities')
    const field = screen.getByLabelText('Facility')
    expect(field).toHaveAttribute('aria-invalid', 'true')
    expect(field).toHaveAccessibleDescription(/Could not load facilities/)
    expect(getFollowUpList).not.toHaveBeenCalled()
  })
})
