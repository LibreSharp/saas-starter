import { useState } from 'react'
import i18n from '@/lib/i18n'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { useAuth } from '../auth/useAuth'
import { formatLimit, formatPrice, planCatalogue, planName } from './plans'
import { CheckIcon, XIcon } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { cn } from '@/lib/utils'

// The plan to point people at: the one the trial gives, else the first paid one.
const recommendedId = planCatalogue.trialPlanId || planCatalogue.plans.find((plan) => !plan.isFree)?.id

// A limit as a phrase: "Up to 25 open todos", "Unlimited members". (A limit of 0 isn't listed:
// the feature it counts shows as not included.)
function limitPhrase(limit: { description: string; limit: number | string | null }) {
  const what = limit.description.toLowerCase()
  return limit.limit === null ? i18n.t('pricing.unlimited', { what }) : i18n.t('pricing.upTo', { limit: formatLimit(limit.limit), what })
}

// /pricing: public and pre-rendered, from the plan catalogue (plans.json).
// The page is pre-rendered in English; in the browser it switches to the chosen language.
export function PricingPage() {
  const { t } = useTranslation()
  const { isAuthenticated } = useAuth()
  const currencies = [...new Set(planCatalogue.plans.flatMap((plan) => plan.prices.map((price) => price.currency)))]
  const [currency, setCurrency] = useState(planCatalogue.currency)

  return (
    <div className="mx-auto max-w-3xl px-6 py-16">
      <h1 className="mb-3 text-4xl font-semibold tracking-tight text-balance">{t('pricing.title')}</h1>
      {Number(planCatalogue.trialDays) > 0 && (
        <p className="mb-6 text-muted-foreground">
          {t('pricing.trial', { plan: planName(planCatalogue.trialPlanId), days: planCatalogue.trialDays })}
        </p>
      )}
      {currencies.length > 1 && (
        <label className="mb-6 flex items-center gap-2 text-sm text-muted-foreground">
          {t('pricing.currency')}
          <NativeSelect size="sm" value={currency} onChange={(event) => setCurrency(event.target.value)}>
            {currencies.map((code) => (
              <NativeSelectOption key={code}>{code}</NativeSelectOption>
            ))}
          </NativeSelect>
        </label>
      )}
      <div className="grid gap-6 sm:grid-cols-2">
        {planCatalogue.plans.map((plan) => {
          const price = plan.prices.find((p) => p.currency === currency) ?? plan.prices[0]
          const recommended = plan.id === recommendedId
          return (
            <Card key={plan.id} role="region" aria-labelledby={`plan-${plan.id}`} className={cn(recommended && 'ring-2 ring-primary')}>
              <CardHeader>
                <CardTitle className="flex items-center gap-2 text-xl">
                  <span id={`plan-${plan.id}`}>{plan.name}</span>
                  {recommended && <Badge>{t('pricing.recommended')}</Badge>}
                </CardTitle>
                <CardDescription>{plan.description}</CardDescription>
              </CardHeader>
              <CardContent className="flex-1">
                <p className="mb-4 text-3xl font-semibold tracking-tight">
                  {formatPrice(plan.isFree || !price ? 0 : price.monthlyAmount, price?.currency ?? currency)}
                  <span className="text-base font-normal text-muted-foreground"> {t('pricing.aMonth')}</span>
                </p>
                <ul className="space-y-2 text-sm">
                  {plan.limits
                    .filter((limit) => limit.limit === null || Number(limit.limit) > 0)
                    .map((limit) => (
                      <li key={limit.name} className="flex items-start gap-2">
                        <CheckIcon aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-primary" />
                        {limitPhrase(limit)}
                      </li>
                    ))}
                  {plan.features.map((feature) => (
                    <li key={feature.name} className="flex items-start gap-2">
                      {feature.included ? (
                        <CheckIcon aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-primary" />
                      ) : (
                        <XIcon aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
                      )}
                      {!feature.included && <span className="sr-only">{t('pricing.notIncluded')} </span>}
                      <span className={feature.included ? '' : 'text-muted-foreground line-through'}>{feature.description}</span>
                    </li>
                  ))}
                </ul>
              </CardContent>
              <CardFooter>
                <Button asChild className="w-full" variant={recommended ? 'default' : 'outline'}>
                  <Link to={isAuthenticated ? '/organisation/billing' : '/register'}>
                    {isAuthenticated ? t('pricing.choose') : plan.isFree || Number(planCatalogue.trialDays) === 0 ? t('pricing.getStarted') : t('home.startTrial')}
                  </Link>
                </Button>
              </CardFooter>
            </Card>
          )
        })}
      </div>
    </div>
  )
}
