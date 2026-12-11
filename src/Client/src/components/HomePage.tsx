import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { BellRingIcon, PaperclipIcon, RadioIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { pages } from '../pages'
import { Notice } from './Messages'

// What another page can show here after redirecting (for example after deleting an account).
export interface HomeLocationState {
  notice?: string
}

// The public landing page, written for the people who'll use the app: what it does for them,
// then a way in. It's an example for the Todos the template comes with. Replace the words with
// your own product's, keeping the shape: a promise, what backs it up, and one clear next step.
const benefits = [
  {
    icon: RadioIcon,
    key: 'live',
  },
  {
    icon: BellRingIcon,
    key: 'reminders',
  },
  {
    icon: PaperclipIcon,
    key: 'files',
  },
]

const has = (path: string) => pages.some((page) => page.path === path)

// The plan catalogue, in the apps that have billing (the others have no such file).
const catalogues = import.meta.glob<{ trialDays: number | string }>('../features/billing/plans.json', { eager: true, import: 'default' })

export function HomePage() {
  const { t } = useTranslation()
  const state = useLocation().state as HomeLocationState | null
  // The ways in this app has: an account (with a trial when the plans give one), or straight in.
  const signUp = has('/register')
  const pricing = has('/pricing')
  const trial = Object.values(catalogues).some((catalogue) => Number(catalogue.trialDays) > 0)
  const signUpLabel = pricing ? (trial ? t('home.startTrial') : t('pricing.getStarted')) : t('home.createAccount')

  return (
    <div className="mx-auto max-w-3xl px-6 py-16 sm:py-24">
      {state?.notice && <Notice className="mb-8">{state.notice}</Notice>}
      <h1 className="max-w-2xl text-4xl font-semibold tracking-tight text-balance sm:text-5xl">
        {t('home.headline')}
      </h1>
      <p className="mt-5 max-w-xl text-lg text-pretty text-muted-foreground">
        {t('home.lead')}
      </p>
      <div className="mt-8 flex flex-wrap gap-3">
        <Button asChild size="lg">
          <Link to={signUp ? '/register' : '/todos'}>{signUp ? signUpLabel : t('home.openTodos')}</Link>
        </Button>
        {pricing && (
          <Button asChild size="lg" variant="outline">
            <Link to="/pricing">{t('home.seePricing')}</Link>
          </Button>
        )}
      </div>
      <ul className="mt-16 grid gap-8 border-t pt-10 sm:grid-cols-3 sm:gap-6">
        {benefits.map(({ icon: Icon, key }) => (
          <li key={key}>
            <Icon aria-hidden="true" className="size-5 text-primary" />
            <h2 className="mt-3 font-medium">{t(`home.${key}Title`)}</h2>
            <p className="mt-1 text-sm text-pretty text-muted-foreground">{t(`home.${key}Text`)}</p>
          </li>
        ))}
      </ul>
    </div>
  )
}
