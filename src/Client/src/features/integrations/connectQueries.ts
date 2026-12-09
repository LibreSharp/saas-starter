import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../lib/api/client'
import { problemMessage } from '../../lib/api/problemDetails'
import i18n from '@/lib/i18n'

// The request an AI assistant (or another app) sent to sign someone in, as the address carries it
// (RFC 6749 with PKCE); the consent page passes it on to the API as it is.
export type AuthorizationRequest = {
  clientId: string | null
  redirectUri: string | null
  responseType: string | null
  codeChallenge: string | null
  codeChallengeMethod: string | null
  scope: string | null
  resource: string | null
  state: string | null
}

export const connectKeys = {
  prompt: (request: AuthorizationRequest) => ['oauth', 'authorization-request', request] as const,
  connections: ['oauth', 'connections'] as const,
}

export function requestFromSearch(params: URLSearchParams): AuthorizationRequest {
  return {
    clientId: params.get('client_id'),
    redirectUri: params.get('redirect_uri'),
    responseType: params.get('response_type'),
    codeChallenge: params.get('code_challenge'),
    codeChallengeMethod: params.get('code_challenge_method'),
    scope: params.get('scope'),
    resource: params.get('resource'),
    state: params.get('state'),
  }
}

// What's being asked, checked by the API: the app's name, the access, and the organisation it would
// act in. A request with something wrong answers an error to show, never a redirect.
export function useAuthorizationPrompt(request: AuthorizationRequest) {
  return useQuery({
    queryKey: connectKeys.prompt(request),
    retry: false,
    queryFn: async () => {
      const { data, error, response } = await api.POST('/api/oauth/authorization-request', { body: request })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('connect.invalid')))
      return data
    },
  })
}

// The person's answer: the address to send the browser to (the app's, with a one-time code or an error).
export function useAuthorize(request: AuthorizationRequest) {
  return useMutation({
    mutationFn: async (approve: boolean) => {
      const { data, error, response } = await api.POST('/api/oauth/authorize', { body: { request, approve } })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('connect.couldNotAnswer')))
      return data.redirectUrl
    },
  })
}

// The apps this person has connected (Settings).
export function useConnections() {
  return useQuery({
    queryKey: connectKeys.connections,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/oauth/connections')
      if (!response.ok || !data) throw new Error(i18n.t('connections.couldNotLoad'))
      return data
    },
  })
}

export function useDisconnect() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const { error, response } = await api.DELETE('/api/oauth/connections/{id}', { params: { path: { id } } })
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('connections.couldNotDisconnect')))
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: connectKeys.connections }),
  })
}
