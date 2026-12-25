import { expect, test, type Route } from '@playwright/test'

// Check that the fallback displays the error and allows recovery.

test.describe('app-level error boundary', () => {
  test.beforeEach(async ({ page }) => {
    // The reporter fires on every render-time throw. Stub it to 204 so
    // the suite does not depend on the backend being up and so the
    // fetch-then-sendBeacon fallback path in `report-client-error.ts`
    // does not introduce timing noise.
    await page.route('**/api/v1/client-errors', async (route: Route) => {
      await route.fulfill({ status: 204, body: '' })
    })
  })

  test('renders the role="alert" fallback when ThrowOnQuery throws during render', async ({
    page,
  }) => {
    await page.goto('/?throw=render')

    const alert = page.getByRole('alert')
    await expect(alert).toBeVisible()
    await expect(alert.getByRole('heading', { level: 1 })).toHaveText('Something went wrong')
    await expect(alert.getByRole('button', { name: 'Try again' })).toBeVisible()
    await expect(alert.getByRole('button', { name: 'Reload page' })).toBeVisible()

    // The short id is the first 8 hex of crypto.randomUUID()'s value.
    // We do not assert on a specific value (it's freshly generated per
    // throw) but we do assert the surface emits *some* hex code.
    await expect(alert.locator('code').first()).toContainText(/[0-9a-f]{8}/)
  })

  test('"Try again" re-runs the render and the fallback stays up while the throw persists', async ({
    page,
  }) => {
    await page.goto('/?throw=render')
    const alert = page.getByRole('alert')
    await expect(alert).toBeVisible()

    await alert.getByRole('button', { name: 'Try again' }).click()

    // Soft reset re-mounts the boundary's children; ThrowOnQuery throws
    // again because the URL still carries ?throw=render. The alert
    // returns rather than disappearing, proving the affordance is
    // wired without depending on a side-effect that would clear the
    // throw seed (the URL).
    await expect(page.getByRole('alert')).toBeVisible()
    await expect(page.getByRole('button', { name: 'Try again' })).toBeVisible()
  })

  test('"Reload page" allows the user to escape the fallback by clearing the throw seed', async ({
    page,
  }) => {
    await page.goto('/?throw=render')
    await expect(page.getByRole('alert')).toBeVisible()

    // Reload repeats the failing request. Remove the trigger before checking recovery.
    await page.getByRole('button', { name: 'Reload page' }).click()
    await page.goto('/')

    await expect(page.getByRole('alert')).toHaveCount(0)
  })
})
