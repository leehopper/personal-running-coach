import { useEffect, useRef } from 'react'
import { useDispatch, useSelector } from 'react-redux'
import { apiSlice } from '~/api/api-slice'
import { authApi, useLogoutMutation } from '~/api/auth.api'
import { reportClientError } from '~/error-boundary/report-client-error'
import { postLogoutBroadcast, subscribeLogoutBroadcast } from '~/modules/auth/lib/broadcast-auth'
import type { AuthState } from '~/modules/auth/models/auth.model'
import { loggedOut, sessionVerified } from '~/modules/auth/store/auth.slice'
import type { AppDispatch, RootState } from '~/modules/app/app.store'

export interface UseAuthReturn {
  status: AuthState['status']
  user: AuthState['user']
  isAuthenticated: boolean
  isUnknown: boolean
  isUnauthenticated: boolean
}

export const useAuth = (): UseAuthReturn => {
  const { status, user } = useSelector((state: RootState) => state.auth)
  return {
    status,
    user,
    isAuthenticated: status === 'authenticated',
    isUnknown: status === 'unknown',
    isUnauthenticated: status === 'unauthenticated',
  }
}

export interface UseSignOutReturn {
  signOut: () => Promise<void>
  isSigningOut: boolean
}

export const useSignOut = (): UseSignOutReturn => {
  const dispatch = useDispatch<AppDispatch>()
  const [logout, { isLoading: isSigningOut }] = useLogoutMutation()

  const signOut = async (): Promise<void> => {
    try {
      await logout(undefined).unwrap()
    } catch (error) {
      reportClientError({
        kind: 'unhandled-rejection',
        error: error instanceof Error ? error : new Error(String(error)),
      })
    } finally {
      dispatch(loggedOut())
      dispatch(apiSlice.util.resetApiState())
      postLogoutBroadcast()
    }
  }

  return { signOut, isSigningOut }
}

// App-boot sequence:
//   1. `GET /xsrf` seeds the antiforgery double-submit pair before any
//      state-changing request can fire.
//   2. `GET /me` determines whether a live session exists. 200 →
//      `sessionVerified`; non-200 → `loggedOut`.
//
// Run once per app mount. Both calls are fire-and-forget from the UI
// perspective. Failures flow into the auth slice, not into a loading
// spinner this hook owns.
export const useAuthBootstrap = (): void => {
  const dispatch = useDispatch<AppDispatch>()

  useEffect(() => {
    let cancelled = false

    const bootstrap = async (): Promise<void> => {
      const xsrfPromise = dispatch(authApi.endpoints.xsrf.initiate(undefined))
      try {
        await xsrfPromise.unwrap()
      } catch {
        // Antiforgery seed fires-and-forgets: mutations read the cookie
        // at send time; if the seed failed the first mutation will.
      } finally {
        xsrfPromise.unsubscribe()
      }

      if (cancelled) return

      const mePromise = dispatch(authApi.endpoints.me.initiate(undefined))
      try {
        const me = await mePromise.unwrap()
        if (!cancelled) {
          dispatch(sessionVerified({ userId: me.userId, email: me.email }))
        }
      } catch {
        if (!cancelled) dispatch(loggedOut())
      } finally {
        mePromise.unsubscribe()
      }
    }

    void bootstrap()

    return () => {
      cancelled = true
    }
  }, [dispatch])
}

// A 401 ends the session without a sign-out. Drop the cached data then too, so
// the next runner to sign in on this tab never sees the last one's. Acting only
// when a session ends leaves a failed login request alone.
export const useClearCacheOnSessionEnd = (): void => {
  const dispatch = useDispatch<AppDispatch>()
  const { status } = useAuth()
  const previousStatus = useRef(status)

  useEffect(() => {
    if (previousStatus.current === 'authenticated' && status === 'unauthenticated') {
      dispatch(apiSlice.util.resetApiState())
    }
    previousStatus.current = status
  }, [dispatch, status])
}

// Cross-tab logout listener. When tab A
// posts a logout message, every other tab listening on the `auth`
// BroadcastChannel flips to `unauthenticated` immediately rather than
// waiting for its next network call to 401.
export const useAuthBroadcastListener = (): void => {
  const dispatch = useDispatch<AppDispatch>()
  useEffect(
    () =>
      subscribeLogoutBroadcast(() => {
        dispatch(loggedOut())
        dispatch(apiSlice.util.resetApiState())
      }),
    [dispatch],
  )
}
