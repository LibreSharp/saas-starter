import { createContext, useContext } from 'react'

// Why the API refused a login with 403 (see LoginProblems in the API). TwoFactorRequired: the
// password was right, and a code is needed too (with twoFactorTicket; see TwoFactorForm).
export type LoginRefusal = 'EmailNotConfirmed' | 'LockedOut' | 'TwoFactorRequired' | 'TwoFactorExpired'

export type LoginResult = { ok: true } | { ok: false; error: string; reason?: LoginRefusal; twoFactorTicket?: string }

// What the person chose at sign-up. acceptedTermsVersion: the version of the terms they ticked to
// accept, when the app has them. productNews: whether they ticked "Send me product news".
export interface RegisterChoices {
  acceptedTermsVersion?: number
  productNews?: boolean
}

export interface AuthContextValue {
  isAuthenticated: boolean
  // Signing back in with the cookie after a reload or in a new tab: not known yet whether signed in.
  isRestoring: boolean
  login: (email: string, password: string) => Promise<LoginResult>
  register: (email: string, password: string, choices?: RegisterChoices) => Promise<{ ok: true } | { ok: false; error: string }>
  logout: () => Promise<void>
}

// Kept out of AuthContext.tsx so that file exports only a component (React fast refresh).
export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider')
  }
  return context
}
