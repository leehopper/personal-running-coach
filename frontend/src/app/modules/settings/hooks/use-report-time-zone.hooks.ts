import { useEffect } from 'react'
import { usePutTimeZoneMutation } from '~/api/settings.api'
import { useAuth } from '~/modules/auth/hooks/auth.hooks'

const RETRY_DELAYS_MS = [2_000, 10_000, 30_000]

/**
 * Tells the server which time zone the runner's device is in, so plans and the
 * coach use the same "today" as the screens, which read the device clock.
 *
 * Reports after sign-in and on every return to the app. It does not skip a zone
 * it has already sent, because the runner's other device may have reported a
 * different one since. A failed report is retried a few times and otherwise
 * stays silent, because the runner has nothing to fix.
 */
export const useReportTimeZone = (): void => {
  const { user } = useAuth()
  const userId = user?.userId
  const [putTimeZone] = usePutTimeZoneMutation()

  useEffect(() => {
    if (userId === undefined) return

    let active = true
    let retryTimer: ReturnType<typeof setTimeout>

    const report = async (attempt: number): Promise<void> => {
      clearTimeout(retryTimer)
      const { timeZone } = Intl.DateTimeFormat().resolvedOptions()
      const { error } = await putTimeZone({ timeZone })
      if (!active || error === undefined || attempt >= RETRY_DELAYS_MS.length) return

      clearTimeout(retryTimer)
      retryTimer = setTimeout(() => {
        void report(attempt + 1)
      }, RETRY_DELAYS_MS[attempt])
    }

    const onVisibilityChange = (): void => {
      if (document.visibilityState === 'visible') void report(0)
    }

    void report(0)
    document.addEventListener('visibilitychange', onVisibilityChange)
    return () => {
      active = false
      clearTimeout(retryTimer)
      document.removeEventListener('visibilitychange', onVisibilityChange)
    }
  }, [putTimeZone, userId])
}
