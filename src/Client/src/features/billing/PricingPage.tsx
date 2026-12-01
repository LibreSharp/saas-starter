import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { useAuth } from '../auth/useAuth'
import { formatLimit, formatPrice, planCatalogue, planName } from './plans'
import { CheckIcon, XIcon } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { cn } from '@/lib/utils'

// The page is pre-rendered at build time, so its text can't depend on the browser's language:
// prices and numbers are formatted for this locale, on the server and in the browser alike.
const locale = 'en'

// The plan to point people at: the one the trial gives, else the first paid one.
const recommendedId = planCatalogue.trialPlanId || planCatalogue.plans.find((plan) => !plan.isFree)?.id

// A limit as a phrase: "Up to 25 open todos", "Unlimited members". (A limit of 0 isn't listed:
// the feature it counts shows as not included.)
function limitPhrase(limit: { description: string; limit: number | string | null }) {
  const what = limit.description.toLowerCase()
  return limit.limit === null ? `Unlimited ${what}` : `Up to ${formatLimit(limit.limit, locale)} ${what}`
}

// /pricing: public and pre-rendered, from the plan catalogue (plans.json).
export function PricingPage() {
  const { isAuthenticated } = useAuth()
  const currencies = [...new Set(planCatalogue.plans.flatMap((plan) => plan.prices.map((price) => price.currency)))]
  const [currency, setCurrency] = useState(planCatalogue.currency)

  return (
    <div className="mx-auto max-w-3xl px-6 py-16">
      <h1 className="mb-3 text-4xl font-semibold tracking-tight text-balance">Pricing</h1>
      {Number(planCatalogue.trialDays) > 0 && (
        <p className="mb-6 text-muted-foreground">
          Every new organisation gets {planName(planCatalogue.trialPlanId)} free for {planCatalogue.trialDays} days, then
          moves to Free unless you upgrade. Nothing is deleted when it does.
        </p>
      )}
      {currencies.length > 1 && (
        <label className="mb-6 flex items-center gap-2 text-sm text-muted-foreground">
          Currency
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
                  {recommended && <Badge>Recommended</Badge>}
                </CardTitle>
                <CardDescription>{plan.description}</CardDescription>
              </CardHeader>
              <CardContent className="flex-1">
                <p className="mb-4 text-3xl font-semibold tracking-tight">
                  {formatPrice(plan.isFree || !price ? 0 : price.monthlyAmount, price?.currency ?? currency, locale)}
                  <span className="text-base font-normal text-muted-foreground"> a month</span>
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
                      {!feature.included && <span className="sr-only">Not included: </span>}
                      <span className={feature.included ? '' : 'text-muted-foreground line-through'}>{feature.description}</span>
                    </li>
                  ))}
                </ul>
              </CardContent>
              <CardFooter>
                <Button asChild className="w-full" variant={recommended ? 'default' : 'outline'}>
                  <Link to={isAuthenticated ? '/organisation/billing' : '/register'}>
                    {isAuthenticated ? 'Choose in your organisation' : plan.isFree ? 'Get started' : 'Start your free trial'}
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
