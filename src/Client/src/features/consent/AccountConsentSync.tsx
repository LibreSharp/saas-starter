import { useEffect, useRef } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { api } from '../../lib/api/client'
import { accountKeys, useMe } from '../account/accountQueries'
import { useAuth } from '../auth/useAuth'
import { applySavedConsent, onConsentChosen, readConsent, type ConsentChoice } from './consent'
import { useConsentOptions } from './consentQueries'

// Keeps a signed-in person's cookie choices with their account (PUT /api/account/consent), as a
// record of what they agreed to and so the banner doesn't ask again on their other devices. When
// they sign in, a choice saved with the account wins; if there's none, this browser's is saved.
// Renders nothing.
export function AccountConsentSync() {
  const { isAuthenticated } = useAuth()
  const options = useConsentOptions()
  return isAuthenticated && options.data?.googleTagManagerId ? <SignedInSync version={options.data.version} /> : null
}

function SignedInSync({ version }: { version: number }) {
  const me = useMe()
  const save = useSaveConsent()
  const { mutate } = save

  // Once per signed-in person.
  const syncedFor = useRef<string | null>(null)
  useEffect(() => {
    if (!me.data || syncedFor.current === me.data.userId) return
    syncedFor.current = me.data.userId
    const saved = me.data.consent
    if (saved && Number(saved.version) === version) {
      applySavedConsent(version, saved)
    } else {
      const local = readConsent(version)
      if (local) mutate({ version, ...local })
    }
  }, [me.data, version, mutate])

  // Choices they make later, on this device.
  useEffect(() => onConsentChosen((chosenVersion, choice) => mutate({ version: chosenVersion, ...choice })), [mutate])

  return null
}

function useSaveConsent() {
  const queryClient = useQueryClient()
  return useMutation({
    // Failing to save isn't worth interrupting anyone for: the browser's cookie still has the
    // choice, and it's saved the next time they sign in here.
    mutationFn: async (choice: ConsentChoice & { version: number }) => {
      const { data } = await api.PUT('/api/account/consent', { body: choice })
      return data ?? null
    },
    onSuccess: (consent) => {
      if (consent) queryClient.invalidateQueries({ queryKey: accountKeys.me })
    },
  })
}
