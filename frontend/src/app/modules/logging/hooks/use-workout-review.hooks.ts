import { skipToken } from '@reduxjs/toolkit/query'
import { useEffect } from 'react'
import { useDispatch, useSelector } from 'react-redux'
import { toast } from 'sonner'
import { apiSlice } from '~/api/api-slice'
import { WorkoutReviewStatus } from '~/api/generated'
import { useGetWorkoutReviewQuery } from '~/api/workout-log.api'
import type { AppDispatch, RootState } from '~/modules/app/app.store'
import {
  reviewSettled,
  type PendingWorkoutReview,
} from '~/modules/logging/store/workout-review.slice'

export const REVIEW_POLL_INTERVAL_MS = 3000

/** Stops following a review that never ends. */
export const REVIEW_GIVE_UP_MS = 20 * 60 * 1000

export const REVIEW_FAILED_MESSAGE =
  'Your run is saved. Your coach couldn’t review it, so your plan hasn’t changed.'

/**
 * Follows the plan review of each saved run and reloads the plan and the conversation when it
 * ends. The server reviews one runner's runs in order, so only the oldest one is polled.
 */
export const useWorkoutReview = (): void => {
  const dispatch = useDispatch<AppDispatch>()
  const review = useSelector(
    (state: RootState): PendingWorkoutReview | undefined => state.workoutReview.pending[0],
  )
  const { currentData, error, isFetching, startedTimeStamp } = useGetWorkoutReviewQuery(
    review?.workoutLogId ?? skipToken,
    { pollingInterval: REVIEW_POLL_INTERVAL_MS, skipPollingIfUnfocused: true },
  )

  const status = currentData?.status ?? WorkoutReviewStatus.Pending
  // Other errors, such as a dropped connection, are left to the next poll.
  const isMissing = error !== undefined && 'status' in error && error.status === 404
  // Polling pauses in the background, so wait for an answer before giving up on return.
  const isOverdue =
    review !== undefined &&
    !isFetching &&
    startedTimeStamp !== undefined &&
    startedTimeStamp - review.savedAt > REVIEW_GIVE_UP_MS
  const settledId =
    status !== WorkoutReviewStatus.Pending || isMissing || isOverdue
      ? review?.workoutLogId
      : undefined

  useEffect(() => {
    if (settledId === undefined) return
    if (status === WorkoutReviewStatus.Failed) {
      toast.error(REVIEW_FAILED_MESSAGE, { id: settledId })
    }
    dispatch(apiSlice.util.invalidateTags(['Plan', 'Conversation']))
    dispatch(reviewSettled(settledId))
  }, [dispatch, settledId, status])
}
