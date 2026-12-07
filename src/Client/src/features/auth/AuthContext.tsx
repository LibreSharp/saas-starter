import { useCallback, useEffect, useRef, useSyncExternalStore, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import i18n from '../../lib/i18n'
import { api, restoreSession } from '../../lib/api/client'
import { getTokens, isRestoring, setTokens, subscribeTokens } from '../../lib/api/authTokens'
import { problemMessage } from '../../lib/api/problemDetails'
import { authOptionsKey } from './authQueries'
import { AuthContext, type LoginRefusal, type LoginResult, type RegisterChoices } from './useAuth'

const signedOut = () => null
const notRestoring = () => false

export function AuthProvider({ children }: { children: ReactNode }) {
  // Signed out while the build pre-renders public pages, and until the first page load has
  // signed back in with the cookie (restoreSession).
  const tokens = useSyncExternalStore(subscribeTokens, getTokens, signedOut)
  const restoring = useSyncExternalStore(subscribeTokens, isRestoring, notRestoring)
  const queryClient = useQueryClient()

  // After a reload or in a new tab, sign back in with the cookie.
  useEffect(() => {
    void restoreSession()
  }, [])

  // Just signed out (logout, or a refresh token that was rejected): drop the user's cached data,
  // so the next person to log in on this browser never sees the previous user's Todos. Only on
  // a change from signed in, and keeping the public sign-in options, which pages that are still
  // showing (the header, the login page) depend on.
  const wasSignedIn = useRef(tokens !== null)
  useEffect(() => {
    if (wasSignedIn.current && !tokens) {
      queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== authOptionsKey[0] })
    }
    wasSignedIn.current = tokens !== null
  }, [tokens, queryClient])

  const login = useCallback(async (email: string, password: string): Promise<LoginResult> => {
    const { data, error, response } = await api.POST('/api/auth/login', { body: { email, password } })
    if (!data) {
      if (response.status === 401) return { ok: false, error: i18n.t('auth.invalidLogin') }
      // 403: the password was right, but the account can't log in yet; the API says why.
      const { reason, twoFactorTicket } = (error ?? {}) as { reason?: LoginRefusal; twoFactorTicket?: string }
      return { ok: false, error: problemMessage(error, i18n.t('auth.loginFailed')), reason, twoFactorTicket }
    }
    setTokens(data)
    return { ok: true }
  }, [])

  const register = useCallback(async (email: string, password: string, choices: RegisterChoices = {}) => {
    const { error, response } = await api.POST('/api/auth/register', { body: { email, password, acceptedTermsVersion: choices.acceptedTermsVersion, productNews: choices.productNews ?? false } })
    if (!response.ok) {
      return { ok: false as const, error: problemMessage(error, i18n.t('auth.registrationFailed')) }
    }
    return { ok: true as const }
  }, [])

  const logout = useCallback(async () => {
    // Revokes the session and deletes the cookie; every other tab signs out too (authTokens.ts).
    if (getTokens()) {
      await api.POST('/api/auth/logout', { body: {} })
    }
    setTokens(null)
  }, [])

  return (
    <AuthContext.Provider value={{ isAuthenticated: tokens !== null, isRestoring: restoring, login, register, logout }}>
      {children}
    </AuthContext.Provider>
  )
}
