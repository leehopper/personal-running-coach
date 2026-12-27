import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { toIsoDateOnly } from '~/modules/logging/schemas/workout-log-form.schema'
import { useToday } from './use-today.hooks'

describe('useToday', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllEnvs()
  })

  // Each case starts one minute before the runner's midnight, then checks the midnight after it,
  // which is 23 or 25 hours later on the days when clocks change.
  it.each([
    ['Pacific/Auckland', '2026-06-12T11:59:00Z', 24, ['2026-06-12', '2026-06-13', '2026-06-14']],
    ['America/New_York', '2027-03-14T04:59:00Z', 23, ['2027-03-13', '2027-03-14', '2027-03-15']],
    ['America/New_York', '2026-11-01T03:59:00Z', 25, ['2026-10-31', '2026-11-01', '2026-11-02']],
  ])('moves on at midnight in %s from %s', (timeZone, now, hoursInDay, [first, second, third]) => {
    vi.stubEnv('TZ', timeZone)
    vi.setSystemTime(new Date(now))
    const { result } = renderHook(() => useToday())
    const advanceMinutes = (minutes: number): void => {
      act(() => {
        vi.advanceTimersByTime(minutes * 60_000)
      })
    }

    expect(toIsoDateOnly(result.current)).toBe(first)
    advanceMinutes(1)
    expect(toIsoDateOnly(result.current)).toBe(second)
    advanceMinutes(hoursInDay * 60 - 1)
    expect(toIsoDateOnly(result.current)).toBe(second)
    advanceMinutes(1)
    expect(toIsoDateOnly(result.current)).toBe(third)
  })

  it('catches up when the runner returns after the device slept through midnight', () => {
    vi.setSystemTime(new Date(2026, 5, 12, 22))
    const { result } = renderHook(() => useToday())

    vi.setSystemTime(new Date(2026, 5, 13, 7))
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'))
    })

    expect(toIsoDateOnly(result.current)).toBe('2026-06-13')
  })

  it('catches up within a minute when waking the device fires no event', () => {
    vi.setSystemTime(new Date(2026, 5, 12, 22))
    const { result } = renderHook(() => useToday())

    vi.setSystemTime(new Date(2026, 5, 13, 7))
    act(() => {
      vi.advanceTimersByTime(60_000)
    })

    expect(toIsoDateOnly(result.current)).toBe('2026-06-13')
  })
})
