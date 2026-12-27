import { useEffect, useState } from 'react'

const MINUTE_MS = 60_000

const isSameDay = (left: Date, right: Date): boolean => left.toDateString() === right.toDateString()

/**
 * A moment on the runner's current calendar day, by the device clock. It changes
 * at midnight and when the runner returns to the app, so a screen left open
 * overnight does not keep showing yesterday's workout.
 *
 * Checks at least once a minute instead of waiting on one long timer: browsers
 * pause timers while a device sleeps, and waking up does not always fire an event.
 */
export const useToday = (): Date => {
  const [today, setToday] = useState(() => new Date())

  useEffect(() => {
    let timer: ReturnType<typeof setTimeout>

    const check = (): void => {
      clearTimeout(timer)
      const now = new Date()
      setToday((previous) => (isSameDay(previous, now) ? previous : now))
      // Built from calendar fields, so it is right on the 23- and 25-hour days too.
      const nextMidnight = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1)
      timer = setTimeout(check, Math.min(MINUTE_MS, nextMidnight.getTime() - now.getTime()))
    }

    check()
    document.addEventListener('visibilitychange', check)
    return () => {
      clearTimeout(timer)
      document.removeEventListener('visibilitychange', check)
    }
  }, [])

  return today
}
