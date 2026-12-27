import { act, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { apiSlice } from '~/api/api-slice'
import { PreferredUnits } from '~/api/generated'
import { onboardingApi } from '~/api/onboarding.api'
import { PatchedRequest } from '~/api/test-helpers'
import { loggedOut, sessionVerified } from '~/modules/auth/store/auth.slice'
import { App } from './app.component'
import { store } from './app.store'

// Runs the real store, guard and page against a stubbed `fetch`. The guard and
// the page share one query, so mocking the hook would hide a remount loop.

const STATE_PATH = '/api/v1/onboarding/state'

const json = (body: unknown, status = 200): Response =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })

const notStarted = (): Response => json({ title: 'Not Found', status: 404 }, 404)

describe('a runner with no onboarding record', () => {
  let stateRequests: number
  let respondToState: () => Response | Promise<Response>

  beforeEach(() => {
    stateRequests = 0
    respondToState = notStarted
    vi.stubGlobal('Request', PatchedRequest)
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = input instanceof Request ? input.url : String(input)
        const { pathname } = new URL(url, window.location.origin)
        switch (pathname) {
          case STATE_PATH:
            stateRequests += 1
            return respondToState()
          case '/api/v1/auth/me':
            return json({ userId: 'usr_1', email: 'runner@example.com' })
          case '/api/v1/settings/units':
            return json({ preferredUnits: PreferredUnits.Kilometers })
          default:
            return new Response(null, { status: 204 })
        }
      }),
    )
    window.history.pushState({}, '', '/')
    store.dispatch(sessionVerified({ userId: 'usr_1', email: 'runner@example.com' }))
  })

  afterEach(() => {
    act(() => {
      store.dispatch(loggedOut())
      store.dispatch(apiSlice.util.resetApiState())
    })
    vi.unstubAllGlobals()
    window.history.pushState({}, '', '/')
  })

  it('goes from / to the onboarding form and stops asking for the state', async () => {
    render(<App />)

    expect(await screen.findByTestId('onboarding-units-field')).toBeInTheDocument()
    expect(window.location.pathname).toBe('/onboarding')

    // Leave time for a remount loop to show itself.
    await act(() => new Promise((resolve) => setTimeout(resolve, 200)))
    expect(screen.getByTestId('onboarding-units-field')).toBeInTheDocument()
    expect(stateRequests).toBeLessThanOrEqual(3)
  })

  it('keeps the same form mounted while the 404 refetches', async () => {
    render(<App />)
    const field = await screen.findByTestId('onboarding-units-field')
    await waitFor(() => {
      expect(
        onboardingApi.endpoints.getOnboardingState.select(undefined)(store.getState()),
      ).toEqual(expect.objectContaining({ isError: true }))
    })

    let finish: ((response: Response) => void) | undefined
    respondToState = () =>
      new Promise((resolve) => {
        finish = resolve
      })
    const before = stateRequests
    act(() => {
      store.dispatch(apiSlice.util.invalidateTags(['Onboarding']))
    })
    await waitFor(() => {
      expect(stateRequests).toBe(before + 1)
    })
    expect(screen.getByTestId('onboarding-units-field')).toBe(field)

    await act(async () => {
      finish?.(notStarted())
      await Promise.resolve()
    })
    expect(screen.getByTestId('onboarding-units-field')).toBe(field)
  })
})
