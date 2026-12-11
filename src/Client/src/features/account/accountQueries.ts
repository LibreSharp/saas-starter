import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, refreshTokens } from '../../lib/api/client'
import { setTokens } from '../../lib/api/authTokens'
import { problemMessage } from '../../lib/api/problemDetails'
import { addPasskey, passkeysSupported } from '../../lib/passkeys'
import i18n from '@/lib/i18n'

export const accountKeys = {
  me: ['me'] as const,
  externalLogins: ['external-logins'] as const,
  passkeys: ['passkeys'] as const,
  preferences: ['preferences'] as const,
  twoFactor: ['two-factor'] as const,
  sessions: ['sessions'] as const,
}

// The signed-in user's profile (id, email, display name).
export function useMe() {
  return useQuery({
    queryKey: accountKeys.me,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/auth/me')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourAccount'))
      return data
    },
  })
}

// The signed-in user's preferences (Identity/UserPreferences.cs), such as their cookie choices.
export function usePreferences() {
  return useQuery({
    queryKey: accountKeys.preferences,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/account/preferences')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourPreferences'))
      return data
    },
  })
}

// Saves the display name straight away. A new email is only used once the link sent to it is
// opened, so the result says where that link went (confirmationSentTo). Changing the email needs
// the password and, with two-factor on, a code (me.hasPassword, me.twoFactorEnabled).
export function useUpdateProfile() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (profile: { email: string; displayName: string | null; currentPassword?: string; twoFactorCode?: string }) => {
      const { data, error, response } = await api.PUT('/api/account/profile', { body: profile })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSaveYourProfile')))
      return data
    },
    onSuccess: ({ profile }) => queryClient.setQueryData(accountKeys.me, profile),
  })
}

// Uploads a new profile picture (already cropped and resized by preparePicture), or removes it.
export function useUploadPicture() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (picture: Blob) => {
      // The body is the picture itself, not JSON.
      const { data, error, response } = await api.PUT('/api/account/picture', {
        body: picture as never,
        bodySerializer: () => picture,
        headers: { 'Content-Type': picture.type },
      })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSaveYourPicture')))
      return data
    },
    onSuccess: (profile) => queryClient.setQueryData(accountKeys.me, profile),
  })
}

export function useRemovePicture() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      const { data, error, response } = await api.DELETE('/api/account/picture')
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotRemoveYourPicture')))
      return data
    },
    onSuccess: (profile) => queryClient.setQueryData(accountKeys.me, profile),
  })
}

export function useChangePassword() {
  return useMutation({
    mutationFn: async (passwords: { currentPassword: string; newPassword: string }) => {
      const { data, error, response } = await api.POST('/api/account/password', { body: passwords })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotChangeYourPassword')))
      return data
    },
    // Every other session is signed out; this one continues with the new tokens.
    onSuccess: (tokens) => setTokens(tokens),
  })
}

// Needs the password, if the account has one, and a code with two-factor on.
export function useDeleteAccount() {
  return useMutation({
    mutationFn: async (confirmation: { password?: string; twoFactorCode?: string }) => {
      const { error, response } = await api.POST('/api/account/delete', {
        body: { password: confirmation.password ?? null, twoFactorCode: confirmation.twoFactorCode ?? null },
      })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotDeleteYourAccount')))
    },
  })
}

// Product news on or off (Settings → Preferences), when the app asks for it (authOptions.productNews).
export function useSaveProductNews() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (subscribed: boolean) => {
      const { data, error, response } = await api.PUT('/api/account/product-news', { body: { subscribed } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSaveYourChoice')))
      return data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.preferences }),
  })
}

// The time zone they chose in Settings → Preferences (the browser's is saved until they do).
export function useSaveTimeZone() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (timeZone: string) => {
      const { data, error, response } = await api.PUT('/api/account/time-zone', { body: { timeZone } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSaveYourChoice')))
      return data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.preferences }),
  })
}

// The Google/GitHub logins linked to this account.
export function useExternalLogins() {
  return useQuery({
    queryKey: accountKeys.externalLogins,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/account/external-logins')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourSignInMethods'))
      return data
    },
  })
}

export function useRemoveExternalLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (provider: string) => {
      const { error, response } = await api.DELETE('/api/account/external-logins/{provider}', {
        params: { path: { provider } },
      })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotRemoveIt')))
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: accountKeys.externalLogins }),
  })
}

// Leaves the app to link a provider: a full-page navigation can't send the access token, so ask
// for a short-lived ticket first (see ExternalLinkTickets in the API). The provider sends the
// browser back to /settings/security#linked=... or /settings/security#error=...
export async function startLinkingExternalLogin(provider: string) {
  const { data } = await api.POST('/api/account/external-logins/link-ticket')
  if (!data) throw new Error(i18n.t('errors.couldNotStartLinking'))
  window.location.assign(`/api/auth/external/${encodeURIComponent(provider)}?link=${encodeURIComponent(data.ticket)}`)
}

// The signed-in user's passkeys.
export function usePasskeys() {
  return useQuery({
    queryKey: accountKeys.passkeys,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/account/passkeys')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourPasskeys'))
      return data
    },
    // Settings hides passkeys where the browser can't use them.
    enabled: passkeysSupported(),
  })
}

export function useAddPasskey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (name: string) => addPasskey(name),
    onSettled: () => queryClient.invalidateQueries({ queryKey: accountKeys.passkeys }),
  })
}

export function useRenamePasskey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, name }: { id: string; name: string }) => {
      const { error, response } = await api.PUT('/api/account/passkeys/{id}', { params: { path: { id } }, body: { name } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotRenameThePasskey')))
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: accountKeys.passkeys }),
  })
}

export function useRemovePasskey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const { error, response } = await api.DELETE('/api/account/passkeys/{id}', { params: { path: { id } } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotRemoveThePasskey')))
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: accountKeys.passkeys }),
  })
}

// Two-factor authentication (Identity/TwoFactor.cs in the API): whether it's on, how many
// recovery codes are left, and whether the back office is waiting for it (an admin, with
// Accounts:RequireTwoFactorForAdmins on).
export function useTwoFactor() {
  return useQuery({
    queryKey: accountKeys.twoFactor,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/account/two-factor')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourTwoFactorSettings'))
      // The API describes integers as number or string; it sends numbers.
      return { enabled: data.enabled, recoveryCodesLeft: Number(data.recoveryCodesLeft), neededForBackOffice: data.neededForBackOffice }
    },
  })
}

// A new key for the authenticator app, as text and as the otpauth:// address for the QR code.
export function useStartTwoFactorSetup() {
  return useMutation({
    mutationFn: async () => {
      const { data, error, response } = await api.POST('/api/account/two-factor/setup')
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotStartTheSetup')))
      return data
    },
  })
}

// enable: a code from the app finishes the setup. recovery-codes: new ones for old. Both return
// the recovery codes, shown once.
export function useTwoFactorCodes(action: 'enable' | 'recovery-codes') {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (code: string) => {
      const { data, error, response } = await api.POST(`/api/account/two-factor/${action}`, { body: { code } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.thatCodeDidntWork')))
      return data.recoveryCodes
    },
    onSettled: async () => {
      // Turning it on can give an admin back the Admin role, in the next tokens.
      if (action === 'enable') await refreshTokens()
      await queryClient.invalidateQueries({ queryKey: accountKeys.twoFactor })
    },
  })
}

export function useDisableTwoFactor() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (code: string) => {
      const { error, response } = await api.POST('/api/account/two-factor/disable', { body: { code } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.thatCodeDidntWork')))
    },
    onSettled: async () => {
      await refreshTokens()
      await queryClient.invalidateQueries({ queryKey: accountKeys.twoFactor })
    },
  })
}

// Where the user is signed in (Features/Account/SessionEndpoints.cs in the API): one entry per
// session, this one first.
export function useSessions() {
  return useQuery({
    queryKey: accountKeys.sessions,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/account/sessions')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourSessions'))
      return data
    },
  })
}

// Signs out one session (id), or every session but this one (id: 'others'), with the password and
// two-factor code the account has.
export function useSignOutSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, password, twoFactorCode }: { id: string; password?: string; twoFactorCode?: string }) => {
      const body = { password: password ?? null, twoFactorCode: twoFactorCode ?? null }
      const { error, response } =
        id === 'others'
          ? await api.POST('/api/account/sessions/sign-out-others', { body })
          : await api.POST('/api/account/sessions/{id}/sign-out', { params: { path: { id } }, body })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotSignOutThatSession')))
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: accountKeys.sessions }),
  })
}
