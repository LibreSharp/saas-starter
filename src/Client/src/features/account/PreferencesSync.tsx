import { useEffect, useRef } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { api } from '../../lib/api/client'
import { applySavedTheme, isTheme, onThemeChosen, readTheme, type Theme } from '../../lib/theme'
import { useAuth } from '../auth/useAuth'
import { applySavedConsent, onConsentChosen, readConsent, type ConsentChoice } from '../consent/consent'
import { useConsentOptions } from '../consent/consentQueries'
import { accountKeys, useMe, usePreferences } from './accountQueries'

// Keeps the choices people make in this browser (the cookie banner, the theme) in their
// preferences (Identity/UserPreferences.cs), so they follow them to their other devices, and the
// cookie choice is on record. When they sign in, a choice saved in their preferences wins; if
// there's none, this browser's is saved. Renders nothing.
export function PreferencesSync() {
  const { isAuthenticated } = useAuth()
  return isAuthenticated ? <SignedInSync /> : null
}

function SignedInSync() {
  const me = useMe()
  const preferences = usePreferences()
  const consentOptions = useConsentOptions()
  const saveConsent = useSavePreference('/api/account/consent').mutate
  const saveTheme = useSavePreference('/api/account/theme').mutate
  // Only when the app asks for consent (Analytics:GoogleTagManagerId).
  const consentVersion = consentOptions.data?.googleTagManagerId ? consentOptions.data.version : null

  // Once per signed-in person.
  const userId = me.data?.userId
  const syncedFor = useRef<string | null>(null)
  useEffect(() => {
    if (!userId || !preferences.data || consentOptions.isPending || syncedFor.current === userId) return
    syncedFor.current = userId
    const saved = preferences.data

    if (isTheme(saved.theme)) applySavedTheme(saved.theme)
    else if (readTheme() !== 'system') saveTheme({ theme: readTheme() })

    if (consentVersion !== null) {
      if (saved.consent && Number(saved.consent.version) === consentVersion) {
        applySavedConsent(consentVersion, saved.consent)
      } else {
        const local = readConsent(consentVersion)
        if (local) saveConsent({ version: consentVersion, ...local })
      }
    }
  }, [userId, preferences.data, consentOptions.isPending, consentVersion, saveConsent, saveTheme])

  // Choices they make later, on this device.
  useEffect(
    () => onConsentChosen((version: number, choice: ConsentChoice) => saveConsent({ version, ...choice })),
    [saveConsent],
  )
  useEffect(() => onThemeChosen((theme: Theme) => saveTheme({ theme })), [saveTheme])

  return null
}

// Saves one preference. Failing to save isn't worth interrupting anyone for: this browser still
// has the choice, and it's saved the next time they sign in here.
function useSavePreference(path: '/api/account/consent' | '/api/account/theme') {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (body: Record<string, unknown>) => {
      const { response } = await api.PUT(path, { body: body as never })
      return response.ok
    },
    onSuccess: (saved) => {
      if (saved) void queryClient.invalidateQueries({ queryKey: accountKeys.preferences })
    },
  })
}
