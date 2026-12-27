import { configureStore } from '@reduxjs/toolkit'
import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { Provider } from 'react-redux'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { apiSlice } from '~/api/api-slice'
import { clearXsrfCookie, PatchedRequest, seedXsrfCookie } from '~/api/test-helpers'
import { authSlice, loggedOut, sessionVerified } from '~/modules/auth/store/auth.slice'
import { useReportTimeZone } from './use-report-time-zone.hooks'

const makeStore = () =>
  configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer, auth: authSlice.reducer },
    middleware: (getDefaultMiddleware) => getDefaultMiddleware().concat(apiSlice.middleware),
  })

const signInAs = (userId: string) => sessionVerified({ userId, email: `${userId}@example.test` })

describe('useReportTimeZone', () => {
  let store: ReturnType<typeof makeStore>
  let fetchMock: ReturnType<typeof vi.fn>
  let status: number

  const bodies = async (): Promise<unknown[]> =>
    Promise.all(
      fetchMock.mock.calls.map(async ([request]) => {
        const sent = request as Request
        expect(sent.method).toBe('PUT')
        expect(sent.url).toContain('/api/v1/settings/time-zone')
        return sent.clone().json() as Promise<unknown>
      }),
    )

  const setDeviceZone = (timeZone: string): void => {
    vi.stubEnv('TZ', timeZone)
  }

  const returnToApp = (): void => {
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'))
    })
  }

  const renderReporter = (): void => {
    renderHook(
      () => {
        useReportTimeZone()
      },
      {
        wrapper: ({ children }: { children: ReactNode }) => (
          <Provider store={store}>{children}</Provider>
        ),
      },
    )
  }

  beforeEach(() => {
    status = 204
    fetchMock = vi.fn().mockImplementation(() => new Response(null, { status }))
    vi.stubGlobal('fetch', fetchMock)
    vi.stubGlobal('Request', PatchedRequest)
    seedXsrfCookie()
    store = makeStore()
    setDeviceZone('Pacific/Auckland')
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    vi.unstubAllEnvs()
    clearXsrfCookie()
  })

  it('waits for sign-in, then reports the device zone', async () => {
    renderReporter()
    expect(fetchMock).not.toHaveBeenCalled()

    act(() => {
      store.dispatch(signInAs('runner-a'))
    })
    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledTimes(1)
    })

    expect(await bodies()).toEqual([{ timeZone: 'Pacific/Auckland' }])
  })

  it('reports again when the device has moved to another zone', async () => {
    store.dispatch(signInAs('runner-a'))
    renderReporter()

    setDeviceZone('Asia/Tokyo')
    returnToApp()

    await waitFor(async () => {
      expect(await bodies()).toEqual([{ timeZone: 'Pacific/Auckland' }, { timeZone: 'Asia/Tokyo' }])
    })
  })

  it('reports the same zone again on return, in case another device replaced it', async () => {
    store.dispatch(signInAs('runner-a'))
    renderReporter()

    returnToApp()

    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledTimes(2)
    })
  })

  it('reports for the next runner who signs in on the same device', async () => {
    store.dispatch(signInAs('runner-a'))
    renderReporter()

    act(() => {
      store.dispatch(loggedOut())
    })
    act(() => {
      store.dispatch(signInAs('runner-b'))
    })

    await waitFor(() => {
      expect(fetchMock).toHaveBeenCalledTimes(2)
    })
  })

  it('retries a failed report without waiting for the runner to leave and return', async () => {
    vi.useFakeTimers()
    try {
      status = 500
      store.dispatch(signInAs('runner-a'))
      renderReporter()
      await act(() => vi.advanceTimersByTimeAsync(1_000))
      expect(fetchMock).toHaveBeenCalledTimes(1)

      status = 204
      await act(() => vi.advanceTimersByTimeAsync(60_000))
      expect(fetchMock).toHaveBeenCalledTimes(2)
    } finally {
      vi.useRealTimers()
    }
  })
})
