import { useQuery } from '@tanstack/react-query'
import i18n from '../../lib/i18n'
import { api } from '../../lib/api/client'

export const authOptionsKey = ['auth-options'] as const

// What the API offers for signing in and up (for example, whether open registration is on).
export function useAuthOptions() {
  return useQuery({
    queryKey: authOptionsKey,
    queryFn: async () => {
      const { data, response } = await api.GET('/api/auth/options')
      if (!response.ok || !data) throw new Error(i18n.t('auth.optionsFailed'))
      return data
    },
    staleTime: Infinity,
  })
}
