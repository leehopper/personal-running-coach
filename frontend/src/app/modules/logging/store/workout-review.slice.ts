import { createSlice, isAnyOf, type PayloadAction } from '@reduxjs/toolkit'
import { conversationApi } from '~/api/conversation.api'
import { workoutLogApi } from '~/api/workout-log.api'
import { loggedOut } from '~/modules/auth/store/auth.slice'

export interface PendingWorkoutReview {
  workoutLogId: string
  /** When the save finished, in epoch milliseconds. */
  savedAt: number
}

export interface WorkoutReviewState {
  /** Saved runs whose plan review has not finished, oldest first. */
  pending: PendingWorkoutReview[]
}

const STORAGE_KEY = 'runcoach-pending-reviews'

const isPendingReview = (value: unknown): value is PendingWorkoutReview =>
  typeof value === 'object' &&
  value !== null &&
  'workoutLogId' in value &&
  typeof value.workoutLogId === 'string' &&
  'savedAt' in value &&
  typeof value.savedAt === 'number'

// Storage can be blocked, and its content can be anything. Either way the app still works,
// it only stops following reviews after a reload.
const readPending = (): PendingWorkoutReview[] => {
  try {
    const stored: unknown = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? '[]')
    return Array.isArray(stored) ? stored.filter(isPendingReview) : []
  } catch {
    return []
  }
}

/** Keeps the pending reviews in this tab, so they survive a page reload. */
export const storePendingReviews = (pending: PendingWorkoutReview[]): void => {
  try {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(pending))
  } catch {
    // See readPending.
  }
}

/**
 * Remembers which saved runs still have a plan review running, so the shell can follow them
 * from any page. The store saves the list with `storePendingReviews`.
 */
export const workoutReviewSlice = createSlice({
  name: 'workoutReview',
  initialState: (): WorkoutReviewState => ({ pending: readPending() }),
  reducers: {
    reviewSettled: (state, action: PayloadAction<string>) => {
      state.pending = state.pending.filter((review) => review.workoutLogId !== action.payload)
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(loggedOut, () => ({ pending: [] }))
      .addMatcher(
        isAnyOf(
          workoutLogApi.endpoints.createWorkoutLog.matchFulfilled,
          conversationApi.endpoints.confirmConversationalLog.matchFulfilled,
        ),
        (state, action) => {
          const { workoutLogId } = action.payload
          if (state.pending.some((review) => review.workoutLogId === workoutLogId)) return
          state.pending.push({ workoutLogId, savedAt: action.meta.fulfilledTimeStamp })
        },
      )
  },
})

export const { reviewSettled } = workoutReviewSlice.actions
