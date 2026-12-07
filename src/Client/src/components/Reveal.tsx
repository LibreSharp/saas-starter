import { useEffect, useRef, useState, type ReactNode } from 'react'
import { PlusIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { useTranslation } from 'react-i18next'

// A form shown on demand ("New API key", "Change password"): a button that opens it in place, so
// a section leads with what's already there rather than with an empty form. Opening it moves focus
// to its first field; closing it, back to the button. children gets close(), for a Cancel button
// and for when the form is done.
//   adds: a "+" on the button, for forms that create something.
//   tone "danger": for leaving, deleting and other things that can't be undone (red text, and a
//     red-edged panel).
export function Reveal({
  label,
  adds = true,
  tone,
  children,
}: {
  label: string
  adds?: boolean
  tone?: 'danger'
  children: (close: () => void) => ReactNode
}) {
  const [open, setOpen] = useState(false)
  const panel = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)
  const wasOpen = useRef(false)

  useEffect(() => {
    if (open) panel.current?.querySelector<HTMLElement>('input, select, textarea')?.focus()
    else if (wasOpen.current) button.current?.focus()
    wasOpen.current = open
  }, [open])

  if (!open)
    return (
      <Button
        ref={button}
        type="button"
        variant="outline"
        size="sm"
        className={cn(tone === 'danger' && 'text-destructive hover:text-destructive')}
        onClick={() => setOpen(true)}
      >
        {adds && <PlusIcon aria-hidden="true" />}
        {label}
      </Button>
    )
  return (
    <div ref={panel} className={cn('rounded-lg border bg-muted/30 p-4', tone === 'danger' && 'border-destructive/40')}>
      {children(() => setOpen(false))}
    </div>
  )
}

// A revealed form's buttons: its own (submit) first, then Cancel.
export function RevealActions({ close, children }: { close: () => void; children: ReactNode }) {
  const { t } = useTranslation()
  return (
    <div className="flex flex-wrap gap-2">
      {children}
      <Button type="button" variant="ghost" onClick={close}>
        {t('common.cancel')}
      </Button>
    </div>
  )
}
