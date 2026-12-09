import { useOutletContext } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, refreshTokens } from '../../lib/api/client'
import { getTokens, setTokens } from '../../lib/api/authTokens'
import { problemMessage } from '../../lib/api/problemDetails'
import i18n from '@/lib/i18n'

export const roles = ['Owner', 'Admin', 'Member'] as const
export type OrganisationRole = (typeof roles)[number]

export const organisationKeys = {
  mine: ['organisations'] as const,
  current: ['organisation'] as const,
  members: ['organisation', 'members'] as const,
  invitations: ['organisation', 'invitations'] as const,
  join: (token: string) => ['join', token] as const,
}

export const canManageMembers = (role?: string) => role === 'Owner' || role === 'Admin'

// The user's organisations; isCurrent marks the one they're working in.
export function useOrganisations() {
  return useQuery({
    queryKey: organisationKeys.mine,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/organisations')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourOrganisations'))
      return data
    },
  })
}

export function useCurrentOrganisation() {
  return useQuery({
    queryKey: organisationKeys.current,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/organisation')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadTheOrganisation'))
      return data
    },
  })
}

export function useMembers() {
  return useQuery({
    queryKey: organisationKeys.members,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/organisation/members')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadTheMembers'))
      return data
    },
  })
}

export function useInvitations(enabled: boolean) {
  return useQuery({
    queryKey: organisationKeys.invitations,
    enabled,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/organisation/invitations')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadTheInvitations'))
      return data
    },
  })
}

// New tokens for another organisation. The organisation in the token changes, so cached data is
// dropped (OrganisationSwitcher) and the realtime connection reconnects (useTodoRealtime).
// Only this tab switches: other tabs share the session's cookie but ask to stay in their own
// organisation when they refresh (client.ts).
export async function switchOrganisation(organisationId: string) {
  if (!getTokens()) throw new Error(i18n.t('errors.youAreSignedOut'))
  const { data, error, response } = await api.POST('/api/organisations/switch', { body: { organisationId } })
  if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSwitchOrganisation')))
  setTokens(data)
}

export function useSwitchOrganisation() {
  return useMutation({ mutationFn: switchOrganisation })
}

// Creates an organisation and switches to it.
export function useCreateOrganisation() {
  return useMutation({
    mutationFn: async (name: string) => {
      const { data, error, response } = await api.POST('/api/organisations', { body: { name } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotCreateTheOrganisation')))
      await switchOrganisation(data.id)
    },
  })
}

export function useRenameOrganisation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (name: string) => {
      const { error, response } = await api.PUT('/api/organisation', { body: { name } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotRenameTheOrganisation')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.current }),
  })
}

// After leaving or deleting the current organisation the token no longer works for it: refreshing
// moves the session to another of the user's organisations (or a new one of their own).
async function moveToAnotherOrganisation() {
  if (!(await refreshTokens())) setTokens(null)
}

// Uploads a new logo (already cropped and resized by preparePicture), or removes it. The switcher
// shows it too, so both lists are refreshed.
// Owners: only members with two-factor authentication can work in the organisation. Members
// without it lose access at once (the API checks every request).
export function useRequireTwoFactor() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (required: boolean) => {
      const { error, response } = await api.PUT('/api/organisation/two-factor', { body: { required } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotChangeTheSetting')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.current }),
  })
}

// Owners: turned off, AI assistants can't reach the organisation's data (the API refuses /mcp at
// once, by API key or connected app, and nobody can connect a new one).
export function useAllowAiAssistants() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (allowed: boolean) => {
      const { error, response } = await api.PUT('/api/organisation/ai-assistants', { body: { allowed } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotChangeTheSetting')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.current }),
  })
}

export function useUploadLogo() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (logo: Blob) => {
      // The body is the picture itself, not JSON.
      const { data, error, response } = await api.PUT('/api/organisation/logo', {
        body: logo as never,
        bodySerializer: () => logo,
        headers: { 'Content-Type': logo.type },
      })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSaveTheLogo')))
      return data
    },
    onSuccess: (organisation) => {
      queryClient.setQueryData(organisationKeys.current, organisation)
      return queryClient.invalidateQueries({ queryKey: organisationKeys.mine })
    },
  })
}

export function useRemoveLogo() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      const { data, error, response } = await api.DELETE('/api/organisation/logo')
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotRemoveTheLogo')))
      return data
    },
    onSuccess: (organisation) => {
      queryClient.setQueryData(organisationKeys.current, organisation)
      return queryClient.invalidateQueries({ queryKey: organisationKeys.mine })
    },
  })
}

export function useDeleteOrganisation() {
  return useMutation({
    mutationFn: async () => {
      const { error, response } = await api.DELETE('/api/organisation')
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotDeleteTheOrganisation')))
      await moveToAnotherOrganisation()
    },
  })
}

export function useChangeRole() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ userId, role }: { userId: string; role: OrganisationRole }) => {
      const { error, response } = await api.PUT('/api/organisation/members/{userId}/role', {
        params: { path: { userId } },
        body: { role },
      })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotChangeTheRole')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.current }),
  })
}

// Removes a member; with your own user id, leaves the organisation.
export function useRemoveMember() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ userId, leaving }: { userId: string; leaving: boolean }) => {
      const { error, response } = await api.DELETE('/api/organisation/members/{userId}', { params: { path: { userId } } })
      if (!response.ok) throw new Error(problemMessage(error, leaving ? 'Could not leave the organisation.' : 'Could not remove the member.'))
      if (leaving) await moveToAnotherOrganisation()
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.members }),
  })
}

export function useInvite() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (invitation: { email: string; role: OrganisationRole }) => {
      const { error, response } = await api.POST('/api/organisation/invitations', { body: invitation })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotSendTheInvitation')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.invitations }),
  })
}

export function useRevokeInvitation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const { error, response } = await api.DELETE('/api/organisation/invitations/{id}', { params: { path: { id } } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotRevokeTheInvitation')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: organisationKeys.invitations }),
  })
}

// The invitation behind a /join link.
export function useInvitation(token: string) {
  return useQuery({
    queryKey: organisationKeys.join(token),
    enabled: token !== '',
    retry: false,
    queryFn: async () => {
      // POST, with the token in the body: a URL would be recorded in traces and logs.
      const { data, response } = await api.POST('/api/join/details', { body: { token } })
      if (response.status === 404) return null
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadTheInvitation'))
      return data
    },
  })
}

// Signed in with the invited email: join, and switch to the organisation.
export function useAcceptInvitation() {
  return useMutation({
    mutationFn: async (token: string) => {
      const { data, error, response } = await api.POST('/api/join', { body: { token } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotAcceptTheInvitation')))
      await switchOrganisation(data.organisationId)
    },
  })
}

// No account yet: create one from the invitation, which signs in to the organisation.
export function useJoinWithNewAccount() {
  return useMutation({
    mutationFn: async ({ token, password }: { token: string; password: string }) => {
      const { data, error, response } = await api.POST('/api/join/register', { body: { token, password } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotCreateYourAccount')))
      setTokens(data)
    },
  })
}

export type CurrentOrganisation = NonNullable<ReturnType<typeof useCurrentOrganisation>['data']>

// The current organisation's tabs (the routes inside OrganisationLayout, routes.ts); Integrations
// only for those who manage it.
export function organisationTabs(role: string, t: (key: string) => string) {
  return [
    { to: '/organisation', label: t('organisation.general'), end: true },
    { to: '/organisation/members', label: t('organisation.members') },
    { to: '/organisation/billing', label: t('organisation.billing') },
    ...(canManageMembers(role) ? [{ to: '/organisation/integrations', label: t('organisation.integrations') }] : []),
  ]
}

// The current organisation, on a page inside OrganisationLayout (which has loaded it).
export function useOrganisation() {
  return useOutletContext<CurrentOrganisation>()
}

