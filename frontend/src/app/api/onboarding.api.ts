import { apiSlice } from '~/api/api-slice'
import type {
  OnboardingStateDto,
  SubmitStructuredAnswersRequest,
} from '~/modules/onboarding/models/onboarding.model'

// Share cookie and antiforgery handling with the other API requests.
// Submit completed topics together so the route guard can read the saved state.
export const onboardingApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    // The API answers 404 until the runner first submits. Store that as `null`
    // rather than as an error: RTK Query refetches an errored query on every
    // mount and reports it as loading again, which kept unmounting the form.
    getOnboardingState: builder.query<OnboardingStateDto | null, undefined>({
      query: () => ({
        url: '/v1/onboarding/state',
        method: 'GET',
        validateStatus: ({ ok, status }) => ok || status === 404,
      }),
      transformResponse: (body: OnboardingStateDto, meta) =>
        meta?.response?.status === 404 ? null : body,
      providesTags: ['Onboarding'],
    }),
    submitStructuredAnswers: builder.mutation<OnboardingStateDto, SubmitStructuredAnswersRequest>({
      query: (body) => ({
        url: '/v1/onboarding/answers',
        method: 'POST',
        body,
      }),
      // Success-gated invalidation: on a completed submission the reloaded state
      // reports `isComplete: true`, so refetching `getOnboardingState` lets the
      // `OnboardingRedirectGuard` (subscribed to the same tag) route the runner to
      // `/` in the same interaction. The callback form returns `[]` on error, RTK
      // Query applies a *static* `invalidatesTags` array on rejected-with-value
      // mutations too, and a rejected submit (400/409/422) leaves onboarding
      // exactly where it was, so a refetch would be pointless. Mirrors
      // `settings.api.ts#putUnitPreference`.
      invalidatesTags: (_result, error) => (error === undefined ? ['Onboarding'] : []),
    }),
  }),
})

export const {
  useGetOnboardingStateQuery,
  useLazyGetOnboardingStateQuery,
  useSubmitStructuredAnswersMutation,
} = onboardingApi
