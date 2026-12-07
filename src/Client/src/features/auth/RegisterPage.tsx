import { Link, useNavigate } from 'react-router'
import { AuthCard } from './AuthCard'
import { useAuthOptions } from './authQueries'
import { ExternalProviderButtons } from './ExternalProviderButtons'
import { RegisterForm } from './RegisterForm'
import type { AuthLocationState } from './routeGuards'
import { useTranslation } from 'react-i18next'

export function RegisterPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const options = useAuthOptions()

  if (options.data?.allowRegistration === false) {
    return (
      <AuthCard
        title={t('auth.createTitle')}
        footer={
          <Link to="/login" className="text-primary underline underline-offset-4">
            {t('auth.logIn')}
          </Link>
        }
      >
        <p className="text-sm text-muted-foreground">{t('auth.inviteOnly')}</p>
      </AuthCard>
    )
  }

  return (
    <AuthCard
      title={t('auth.createTitle')}
      footer={
        <p>
          {t('auth.haveAccount')}{' '}
          <Link to="/login" className="text-primary underline underline-offset-4">
            {t('auth.logIn')}
          </Link>
        </p>
      }
    >
      <RegisterForm
        onSuccess={(email) =>
          navigate('/login', {
            state: {
              notice: t('auth.accountCreated', { email }),
            } satisfies AuthLocationState,
          })
        }
      />
      <ExternalProviderButtons />
    </AuthCard>
  )
}
