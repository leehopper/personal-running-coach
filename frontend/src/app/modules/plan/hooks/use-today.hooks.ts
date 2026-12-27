import { useEffect, useState } from 'react'

/**
 * The current moment on the device clock, refreshed at the runner's midnight and
 * whenever they return to the app, so a screen left open overnight does not keep
 * showing yesterday's workout.
 */
export const useToday = (): Date => {
  const [today, setToday] = useState(() => new Date())

  useEffect(() => {
    const refresh = (): void => {
      if (document.visibilityState === 'visible') setToday(new Date())
    }

    // Built from calendar fields, so it is right on the 23- and 25-hour days too.
    const now = new Date()
    const nextMidnight = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1)
    const timer = setTimeout(refresh, nextMidnight.getTime() - now.getTime())
    document.addEventListener('visibilitychange', refresh)
    return () => {
      clearTimeout(timer)
      document.removeEventListener('visibilitychange', refresh)
    }
  }, [today])

  return today
}
