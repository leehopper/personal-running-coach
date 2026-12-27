import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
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

const selectState = onboardingApi.endpoints.getOnboardingState.select(undefined)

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

  it('goes from / to the onboarding form and asks for the state once', async () => {
    render(<App />)

    expect(await screen.findByTestId('onboarding-units-field')).toBeInTheDocument()
    expect(window.location.pathname).toBe('/onboarding')

    // Leave time for a remount loop to show itself.
    await act(() => new Promise((resolve) => setTimeout(resolve, 200)))
    expect(screen.getByTestId('onboarding-units-field')).toBeInTheDocument()
    expect(stateRequests).toBe(1)
  })

  it('keeps typed answers while the state refetches', async () => {
    const user = userEvent.setup()
    render(<App />)
    const narrative = await screen.findByTestId('narrative-field')
    await user.type(narrative, 'Back from a calf strain')

    let finish: ((response: Response) => void) | undefined
    respondToState = () =>
      new Promise((resolve) => {
        finish = resolve
      })
    act(() => {
      store.dispatch(apiSlice.util.invalidateTags(['Onboarding']))
    })
    await waitFor(() => {
      expect(stateRequests).toBe(2)
    })
    expect(screen.getByTestId('narrative-field')).toBe(narrative)

    finish?.(notStarted())
    await waitFor(() => {
      expect(selectState(store.getState()).status).toBe('fulfilled')
    })
    expect(screen.getByTestId('narrative-field')).toBe(narrative)
    expect(narrative).toHaveValue('Back from a calf strain')
  })

  it('offers a retry when the state fails to load, then shows the form', async () => {
    const user = userEvent.setup()
    respondToState = () => json({ title: 'Unavailable' }, 503)
    render(<App />)
    const retry = await screen.findByRole('button', { name: /retry/i })

    respondToState = notStarted
    await user.click(retry)
    expect(await screen.findByTestId('onboarding-units-field')).toBeInTheDocument()
  })

  it('forgets the missing record when the session expires', async () => {
    render(<App />)
    await screen.findByTestId('onboarding-units-field')

    act(() => {
      store.dispatch(loggedOut())
    })
    await waitFor(() => {
      expect(selectState(store.getState()).isUninitialized).toBe(true)
    })
  })
})
