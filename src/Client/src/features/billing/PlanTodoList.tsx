import { useEffect } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { useQueryClient } from '@tanstack/react-query'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { TodoList } from '../todos/TodoList'
import { useTodos } from '../todos/todoQueries'
import { billingKeys, useBilling } from './billingQueries'

// The Todo list within the organisation's plan: reminders only if the plan includes them, and a
// warning as open Todos near the plan's limit. The API enforces both (402 Payment Required); this
// only explains them before the user runs into them.
export function PlanTodoList() {
  const { t } = useTranslation()
  const billing = useBilling()
  const todos = useTodos()
  const queryClient = useQueryClient()

  // Open Todos count towards the limit, so refresh the usage whenever the list changes (here or,
  // through realtime updates, in another tab).
  const refreshBilling = () => void queryClient.invalidateQueries({ queryKey: billingKeys.summary })
  useEffect(refreshBilling, [todos.dataUpdatedAt, queryClient])

  const plan = billing.data
  const open = plan?.limits.find((limit) => limit.name === 'OpenTodos')
  const notice =
    plan && open && (open.reached || open.nearLimit) ? (
      <Alert role="status" variant="warning" className="mb-4">
        <AlertDescription>
        <Trans
          i18nKey={open.reached ? 'billing.todoLimitReached' : 'billing.todoLimitNear'}
          values={{ plan: plan.planName, limit: open.limit, used: open.used }}
          components={{ upgrade: <Link to="/pricing" className="font-medium underline" /> }}
        />
        </AlertDescription>
      </Alert>
    ) : undefined

  return (
    <TodoList
      // Until the plan has loaded, offer reminders; the API refuses them if the plan doesn't include them.
      remindersEnabled={plan ? plan.features.includes('TodoReminders') : true}
      reminderUpsell={
        <Link to="/pricing" className="text-sm text-muted-foreground underline underline-offset-4">
          {t('billing.remindersUpgrade')}
        </Link>
      }
      notice={notice}
      onReminderSet={refreshBilling}
    />
  )
}
