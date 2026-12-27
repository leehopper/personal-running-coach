import type { ReactElement } from 'react'
import { Outlet } from 'react-router-dom'
import { TabBar, TAB_BAR_CLEARANCE } from '~/modules/app/components/tab-bar/tab-bar.component'
import { useWorkoutReview } from '~/modules/logging/hooks/use-workout-review.hooks'

/**
 * Shared shell for every authenticated route: a scrollable content region
 * (the routed page via `<Outlet />`) plus the fixed `<TabBar />`. The
 * content region is padded by `TAB_BAR_CLEARANCE` so no page content ever
 * renders behind the bar. `/login`, `/register`, and
 * `/onboarding` are NOT nested under this layout, they render with no tab
 * bar at all. Not every nested route is onboarding-gated: `/settings` is
 * deliberately left without an `OnboardingRedirectGuard`.
 *
 * It also follows background plan reviews, so the runner can leave the log form
 * for any page and still see the plan update.
 */
export const ShellLayout = (): ReactElement => {
  useWorkoutReview()

  return (
    <div className="min-h-dvh bg-background">
      <div style={{ paddingBottom: TAB_BAR_CLEARANCE }}>
        <Outlet />
      </div>
      <TabBar />
    </div>
  )
}
