import { configureStore } from '@reduxjs/toolkit'
import { setupListeners } from '@reduxjs/toolkit/query'
import { apiSlice } from '~/api/api-slice'
import { authSlice } from '~/modules/auth/store/auth.slice'
import {
  storePendingReviews,
  workoutReviewSlice,
} from '~/modules/logging/store/workout-review.slice'

export const store = configureStore({
  reducer: {
    [authSlice.name]: authSlice.reducer,
    [workoutReviewSlice.name]: workoutReviewSlice.reducer,
    [apiSlice.reducerPath]: apiSlice.reducer,
  },
  middleware: (getDefaultMiddleware) => getDefaultMiddleware().concat(apiSlice.middleware),
})

// Enables `refetchOnFocus` / `refetchOnReconnect` for RTK Query when
// consumers opt in at the endpoint or hook level.
setupListeners(store.dispatch)

let storedReviews = store.getState().workoutReview.pending
store.subscribe(() => {
  const { pending } = store.getState().workoutReview
  if (pending === storedReviews) return
  storedReviews = pending
  storePendingReviews(pending)
})

export type RootState = ReturnType<typeof store.getState>
export type AppDispatch = typeof store.dispatch
