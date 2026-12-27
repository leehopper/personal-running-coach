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

const initialState: WorkoutReviewState = { pending: [] }

/**
 * Remembers which saved runs still have a plan review running, so the shell can follow them
 * from any page. A page reload starts empty, and loads the current plan anyway.
 */
export const workoutReviewSlice = createSlice({
  name: 'workoutReview',
  initialState,
  reducers: {
    reviewSettled: (state, action: PayloadAction<string>) => {
      state.pending = state.pending.filter((review) => review.workoutLogId !== action.payload)
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(loggedOut, () => initialState)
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
