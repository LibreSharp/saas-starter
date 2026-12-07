import { Link, useLocation } from 'react-router'
import { Notice } from '../../components/Messages'
import { AuthCard } from './AuthCard'
import { useAuthOptions } from './authQueries'
import { ExternalProviderButtons } from './ExternalProviderButtons'
import { LoginForm } from './LoginForm'
import type { AuthLocationState } from './routeGuards'
import { useTranslation } from 'react-i18next'

export function LoginPage() {
  const { t } = useTranslation()
  const state = useLocation().state as AuthLocationState | null
  const options = useAuthOptions()

  // After a successful login, GuestOnly redirects to the page the user was going to.
  return (
    <AuthCard
      title={t('auth.logIn')}
      footer={
        <>
          <Link to="/forgot-password" className="text-primary underline underline-offset-4">
            {t('auth.forgotPassword')}
          </Link>
          {options.data?.allowRegistration !== false && (
            <p>
              {t('auth.noAccount')}{' '}
              <Link to="/register" className="text-primary underline underline-offset-4">
                {t('auth.register')}
              </Link>
            </p>
          )}
        </>
      }
    >
      {state?.notice && <Notice>{state.notice}</Notice>}
      <LoginForm />
      <ExternalProviderButtons />
    </AuthCard>
  )
}
