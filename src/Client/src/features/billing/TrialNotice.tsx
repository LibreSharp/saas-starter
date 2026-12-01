import { Link } from 'react-router'
import { cn } from '@/lib/utils'
import { daysLeft, useBilling } from './billingQueries'

// In the sidebar, under the navigation: how long the organisation's trial has left, or that a
// payment failed, linking to its billing. Nothing on a plan that's paid up (or free).
export function TrialNotice() {
  const billing = useBilling()
  if (!billing.data) return null
  const { status, planName, trialEndsAt } = billing.data
  if (status !== 'Trial' && status !== 'PastDue') return null

  const failed = status === 'PastDue'
  const days = daysLeft(trialEndsAt)
  return (
    <Link
      to="/organisation/billing"
      className={cn(
        'mt-auto block rounded-lg border bg-background px-3 py-2.5 text-sm transition-colors hover:bg-sidebar-accent/60',
        failed && 'border-destructive/40',
      )}
    >
      <span className={cn('block font-medium', failed && 'text-destructive')}>{failed ? 'Payment failed' : `${planName} trial`}</span>
      <span className="block text-xs text-muted-foreground">
        {failed ? 'Update your payment details' : `${days} ${days === 1 ? 'day' : 'days'} left · see plans`}
      </span>
    </Link>
  )
}
