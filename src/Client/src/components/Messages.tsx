import type { ReactNode } from 'react'
import { CheckIcon } from 'lucide-react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { cn } from '@/lib/utils'

// A request's error, under the form or button that made it. Nothing when there's no error.
export function ErrorText({ error, className }: { error: Error | null | undefined; className?: string }) {
  return error ? (
    <p role="alert" className={cn('text-sm text-destructive', className)}>
      {error.message}
    </p>
  ) : null
}

// That something worked, under the form or button that did it: with a tick, so it doesn't rely on
// its colour alone.
export function SuccessText({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <p role="status" className={cn('flex items-start gap-1.5 text-sm text-emerald-700 dark:text-emerald-300', className)}>
      <CheckIcon aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
      <span>{children}</span>
    </p>
  )
}

// A message on its own line: a confirmation ("Check your email"), a warning, or an error.
// Confirmations and warnings are announced politely (role "status"); errors at once ("alert").
export function Notice({
  tone = 'success',
  children,
  className,
}: {
  tone?: 'success' | 'warning' | 'error'
  children: ReactNode
  className?: string
}) {
  return (
    <Alert
      role={tone === 'error' ? 'alert' : 'status'}
      variant={tone === 'error' ? 'destructive' : tone}
      className={className}
    >
      <AlertDescription>{children}</AlertDescription>
    </Alert>
  )
}
