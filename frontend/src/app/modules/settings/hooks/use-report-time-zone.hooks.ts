import { useEffect, useRef } from 'react'
import { usePutTimeZoneMutation } from '~/api/settings.api'
import { useAuth } from '~/modules/auth/hooks/auth.hooks'

/**
 * Tells the server which time zone the runner's device is in, so plans and the
 * coach use the same "today" as the screens, which read the device clock.
 *
 * Reports after sign-in and, when the runner has travelled, on the next return
 * to the app. A failed report is retried on the next return. It stays silent
 * because the runner has nothing to fix: until a report succeeds the server
 * uses the last zone it knows.
 */
export const useReportTimeZone = (): void => {
  const { user } = useAuth()
  const userId = user?.userId
  const [putTimeZone] = usePutTimeZoneMutation()
  const lastReport = useRef<string | null>(null)

  useEffect(() => {
    if (userId === undefined) return

    const report = async (): Promise<void> => {
      if (document.visibilityState !== 'visible') return
      const { timeZone } = Intl.DateTimeFormat().resolvedOptions()
      const key = `${userId} ${timeZone}`
      if (lastReport.current === key) return

      lastReport.current = key
      const result = await putTimeZone({ timeZone })
      if (result.error !== undefined && lastReport.current === key) {
        lastReport.current = null
      }
    }

    const onVisibilityChange = (): void => {
      void report()
    }

    void report()
    document.addEventListener('visibilitychange', onVisibilityChange)
    return () => {
      document.removeEventListener('visibilitychange', onVisibilityChange)
    }
  }, [putTimeZone, userId])
}
