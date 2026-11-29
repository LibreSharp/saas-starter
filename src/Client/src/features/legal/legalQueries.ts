import { useQuery } from '@tanstack/react-query'
import { api } from '../../lib/api/client'

export const legalOptionsKey = ['legal-options'] as const

// The terms and privacy policy's addresses (null: not set) and version (Legal settings on the
// server). With neither set, there's nothing to link to or accept.
export function useLegalOptions() {
  return useQuery({
    queryKey: legalOptionsKey,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/legal/options')
      if (!response.ok || !data) throw new Error('Could not load the terms.')
      const enabled = data.termsUrl !== null || data.privacyUrl !== null
      // The API describes integers as number or string; it sends numbers.
      return { termsUrl: data.termsUrl, privacyUrl: data.privacyUrl, version: Number(data.version), enabled }
    },
    staleTime: Infinity,
  })
}
