import type { ReactElement } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import { useAuth } from '~/modules/auth/hooks/auth.hooks'

export interface RequireAuthProps {
  children: ReactElement
}

// Wait for the initial session query. Redirect signed-out visitors to login and preserve the
// destination so they can return after signing in.
export const RequireAuth = ({ children }: RequireAuthProps) => {
  const { status } = useAuth()
  const location = useLocation()

  if (status === 'unknown') {
    return (
      <div
        className="flex min-h-screen items-center justify-center"
        role="status"
        aria-live="polite"
      >
        <span className="text-sm text-muted-foreground">Loading…</span>
      </div>
    )
  }

  if (status === 'unauthenticated') {
    const next = location.pathname + location.search + location.hash
    return <Navigate to="/login" state={{ next }} replace />
  }

  return children
}
