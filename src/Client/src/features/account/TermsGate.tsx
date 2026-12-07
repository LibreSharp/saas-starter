import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Trans, useTranslation } from 'react-i18next'
import {
  AlertDialog,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog'
import { Button } from '@/components/ui/button'
import { api } from '../../lib/api/client'
import { problemMessage } from '../../lib/api/problemDetails'
import { useAuth } from '../auth/useAuth'
import { LegalDocuments } from '../legal/LegalLinks'
import { useLegalOptions } from '../legal/legalQueries'
import { accountKeys, usePreferences } from './accountQueries'

// Asks a signed-in person to accept the current terms and privacy policy (Legal settings on the
// server) when they haven't: they signed up with Google or GitHub, were invited, or accepted an
// older version. People who sign up with the form accept them there. They can accept, or sign out.
export function TermsGate() {
  const { isAuthenticated } = useAuth()
  const legal = useLegalOptions()
  return isAuthenticated && legal.data?.enabled ? (
    <SignedInTermsGate version={legal.data.version} termsUrl={legal.data.termsUrl} privacyUrl={legal.data.privacyUrl} />
  ) : null
}

function SignedInTermsGate({ version, termsUrl, privacyUrl }: { version: number; termsUrl: string | null; privacyUrl: string | null }) {
  const { t } = useTranslation()
  const { logout } = useAuth()
  const preferences = usePreferences()
  const accept = useAcceptTerms()
  const accepted = preferences.data?.terms
  if (!preferences.data || (accepted && Number(accepted.version) === version)) return null

  return (
    <AlertDialog open>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{accepted ? t('terms.updated') : t('terms.accept')}</AlertDialogTitle>
          <AlertDialogDescription>
            <Trans i18nKey="terms.keepUsing" components={{ documents: <LegalDocuments termsUrl={termsUrl} privacyUrl={privacyUrl} /> }} />
          </AlertDialogDescription>
        </AlertDialogHeader>
        {accept.error && (
          <p role="alert" className="text-sm text-destructive">
            {accept.error.message}
          </p>
        )}
        <AlertDialogFooter>
          <Button variant="outline" onClick={() => void logout()}>
            {t('sessions.signOut')}
          </Button>
          <Button disabled={accept.isPending} onClick={() => accept.mutate(version)}>
            {t('terms.acceptButton')}
          </Button>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}

function useAcceptTerms() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (version: number) => {
      const { error, response } = await api.PUT('/api/account/terms', { body: { version } })
      if (!response.ok) throw new Error(problemMessage(error, t('common.saveFailed')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.preferences }),
  })
}
