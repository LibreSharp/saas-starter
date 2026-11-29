import { useQuery } from '@tanstack/react-query'
import { api } from '../../lib/api/client'

export const consentOptionsKey = ['consent-options'] as const

// The Tag Manager container (null: analytics is off, so there's nothing to ask) and the cookie
// policy's version (Analytics settings on the server).
export function useConsentOptions() {
  return useQuery({
    queryKey: consentOptionsKey,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/consent/options')
      if (!response.ok || !data) throw new Error('Could not load the cookie settings.')
      // The API describes integers as number or string; it sends numbers.
      return { googleTagManagerId: data.googleTagManagerId, version: Number(data.version) }
    },
    staleTime: Infinity,
  })
}
