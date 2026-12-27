import { configureStore } from '@reduxjs/toolkit'
import { act, renderHook } from '@testing-library/react'
import type { ReactNode } from 'react'
import { Provider } from 'react-redux'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { apiSlice } from '~/api/api-slice'
import { conversationApi } from '~/api/conversation.api'
import type { CreateWorkoutLogRequest } from '~/api/generated'
import { WorkoutReviewStatus } from '~/api/generated'
import { planApi } from '~/api/plan.api'
import { clearXsrfCookie, PatchedRequest, seedXsrfCookie } from '~/api/test-helpers'
import { workoutLogApi } from '~/api/workout-log.api'
import { authSlice, loggedOut } from '~/modules/auth/store/auth.slice'
import {
  storePendingReviews,
  workoutReviewSlice,
} from '~/modules/logging/store/workout-review.slice'
import {
  REVIEW_FAILED_MESSAGE,
  REVIEW_GIVE_UP_MS,
  REVIEW_POLL_INTERVAL_MS,
  useWorkoutReview,
} from './use-workout-review.hooks'

const { toastErrorMock } = vi.hoisted(() => ({ toastErrorMock: vi.fn() }))
vi.mock('sonner', () => ({ toast: { error: toastErrorMock } }))

// Redux batches updates per animation frame, so a response takes a few frames to reach the hook.
const SETTLE_MS = 100

const RUN: CreateWorkoutLogRequest = {
  idempotencyKey: '00000000-0000-0000-0000-00000000abcd',
  occurredOn: '2026-06-06',
  distanceMeters: 5000,
  durationSeconds: 1800,
  completionStatus: 0,
}

const json = (body: unknown, status = 200): Response =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })

const review = (workoutLogId: string, status: WorkoutReviewStatus): Response =>
  json({ workoutLogId, status })

const makeStore = () =>
  configureStore({
    reducer: {
      [authSlice.name]: authSlice.reducer,
      [workoutReviewSlice.name]: workoutReviewSlice.reducer,
      [apiSlice.reducerPath]: apiSlice.reducer,
    },
    middleware: (getDefaultMiddleware) => getDefaultMiddleware().concat(apiSlice.middleware),
  })

describe('useWorkoutReview', () => {
  let store: ReturnType<typeof makeStore>
  let fetchMock: ReturnType<typeof vi.fn>
  let reviewResponse: (workoutLogId: string) => Response
  let nextLogId: string
  let responseDelayMs: number

  const callsTo = (path: string): number =>
    fetchMock.mock.calls.filter((call) => (call[0] as Request).url.includes(path)).length

  const pendingIds = (): string[] =>
    store.getState().workoutReview.pending.map((pending) => pending.workoutLogId)

  const advance = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms))

  const saveRun = async (workoutLogId: string): Promise<void> => {
    nextLogId = workoutLogId
    await act(async () => {
      await store.dispatch(workoutLogApi.endpoints.createWorkoutLog.initiate(RUN))
    })
    await advance(SETTLE_MS)
  }

  beforeEach(async () => {
    vi.useFakeTimers()
    store = makeStore()
    responseDelayMs = 0
    reviewResponse = (id) => review(id, WorkoutReviewStatus.Pending)
    fetchMock = vi.fn().mockImplementation((input: Request) => {
      const reviewedId = /logs\/([^/]+)\/review/.exec(input.url)?.[1]
      if (reviewedId !== undefined) {
        const response = reviewResponse(reviewedId)
        return new Promise((resolve) => setTimeout(() => resolve(response), responseDelayMs))
      }
      if (input.url.includes('/plan/current')) return Promise.resolve(json({ planId: 'plan-1' }))
      if (input.url.includes('/timeline')) return Promise.resolve(json({ turns: [] }))
      if (input.url.includes('/logs/confirm'))
        return Promise.resolve(json({ workoutLogId: nextLogId }))
      return Promise.resolve(json({ workoutLogId: nextLogId }, 201))
    })
    vi.stubGlobal('fetch', fetchMock)
    vi.stubGlobal('Request', PatchedRequest)
    seedXsrfCookie()

    // Stands in for the home page, which shows the plan and the conversation.
    await store.dispatch(planApi.endpoints.getCurrentPlan.initiate(undefined))
    await store.dispatch(conversationApi.endpoints.getConversationTimeline.initiate(undefined))
    renderHook(() => useWorkoutReview(), {
      wrapper: ({ children }: { children: ReactNode }) => (
        <Provider store={store}>{children}</Provider>
      ),
    })
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
    vi.clearAllMocks()
    sessionStorage.clear()
    clearXsrfCookie()
  })

  it('sends nothing until a run is saved', async () => {
    await advance(REVIEW_POLL_INTERVAL_MS * 3)
    expect(callsTo('/review')).toBe(0)
  })

  it('polls until the review ends, then reloads the plan and conversation once and stops', async () => {
    await saveRun('log-1')
    await advance(REVIEW_POLL_INTERVAL_MS)
    expect(callsTo('/logs/log-1/review')).toBe(2)
    expect(callsTo('/plan/current')).toBe(2)

    reviewResponse = (id) => review(id, WorkoutReviewStatus.Reviewed)
    await advance(REVIEW_POLL_INTERVAL_MS)
    expect(callsTo('/plan/current')).toBe(3)
    expect(callsTo('/timeline')).toBe(3)
    expect(pendingIds()).toEqual([])

    const settled = callsTo('/review')
    await advance(REVIEW_POLL_INTERVAL_MS * 3)
    expect(callsTo('/review')).toBe(settled)
    expect(toastErrorMock).not.toHaveBeenCalled()
  })

  it('says the run is saved when the review fails', async () => {
    reviewResponse = (id) => review(id, WorkoutReviewStatus.Failed)
    await saveRun('log-1')

    expect(toastErrorMock).toHaveBeenCalledExactlyOnceWith(REVIEW_FAILED_MESSAGE, { id: 'log-1' })
    expect(pendingIds()).toEqual([])
  })

  it('follows a run confirmed in chat', async () => {
    nextLogId = 'chat-1'
    await act(async () => {
      await store.dispatch(
        conversationApi.endpoints.confirmConversationalLog.initiate({
          clientMessageId: 'cm-1',
          draft: {
            occurredOn: '2026-06-06',
            distanceValue: 5,
            distanceUnit: 0,
            durationHours: 0,
            durationMinutes: 25,
            durationSeconds: 0,
            completionStatus: 0,
            notes: null,
          },
        }),
      )
    })
    await advance(SETTLE_MS)

    expect(callsTo('/logs/chat-1/review')).toBe(1)
  })

  it('moves to the next saved run when the first review ends', async () => {
    await saveRun('log-1')
    await saveRun('log-2')
    expect(callsTo('/logs/log-2/review')).toBe(0)

    reviewResponse = (id) =>
      review(id, id === 'log-1' ? WorkoutReviewStatus.Reviewed : WorkoutReviewStatus.Pending)
    await advance(REVIEW_POLL_INTERVAL_MS)

    expect(pendingIds()).toEqual(['log-2'])
    expect(callsTo('/logs/log-2/review')).toBe(1)
  })

  it('keeps polling through a server error', async () => {
    reviewResponse = () => json({ title: 'down' }, 503)
    await saveRun('log-1')
    expect(pendingIds()).toEqual(['log-1'])

    reviewResponse = (id) => review(id, WorkoutReviewStatus.Reviewed)
    await advance(REVIEW_POLL_INTERVAL_MS)
    expect(pendingIds()).toEqual([])
  })

  it('stops when the run no longer exists', async () => {
    reviewResponse = () => json({ title: 'missing' }, 404)
    await saveRun('log-1')
    expect(pendingIds()).toEqual([])
    expect(toastErrorMock).not.toHaveBeenCalled()
  })

  it('gives up on a review that never ends', async () => {
    await saveRun('log-1')
    await advance(REVIEW_GIVE_UP_MS + REVIEW_POLL_INTERVAL_MS)
    expect(pendingIds()).toEqual([])
  })

  it('reads the result before giving up when the runner returns late', async () => {
    await saveRun('log-1')
    const hidden = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden')
    act(() => {
      store.dispatch(apiSlice.internalActions.onFocusLost())
    })
    const before = callsTo('/review')
    await advance(REVIEW_GIVE_UP_MS * 2)
    expect(callsTo('/review')).toBe(before)
    hidden.mockRestore()
    responseDelayMs = 500

    reviewResponse = (id) => review(id, WorkoutReviewStatus.Failed)
    act(() => {
      store.dispatch(apiSlice.internalActions.onFocus())
    })
    await advance(REVIEW_POLL_INTERVAL_MS + responseDelayMs + SETTLE_MS)

    expect(toastErrorMock).toHaveBeenCalledExactlyOnceWith(REVIEW_FAILED_MESSAGE, { id: 'log-1' })
  })

  it('restores pending reviews after a reload', async () => {
    const pending = [{ workoutLogId: 'log-1', savedAt: Date.now() }]
    storePendingReviews(pending)
    expect(makeStore().getState().workoutReview.pending).toEqual(pending)
  })

  it('ignores stored reviews it cannot read', () => {
    sessionStorage.setItem('runcoach-pending-reviews', '[{"workoutLogId":1}]')
    expect(makeStore().getState().workoutReview.pending).toEqual([])
    sessionStorage.setItem('runcoach-pending-reviews', '{')
    expect(makeStore().getState().workoutReview.pending).toEqual([])
  })

  it('forgets pending reviews on sign-out', async () => {
    await saveRun('log-1')
    act(() => {
      store.dispatch(loggedOut())
    })
    const before = callsTo('/review')
    await advance(REVIEW_POLL_INTERVAL_MS * 2)

    expect(pendingIds()).toEqual([])
    expect(callsTo('/review')).toBe(before)
  })
})
