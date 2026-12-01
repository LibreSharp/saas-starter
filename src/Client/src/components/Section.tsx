import type { ReactNode } from 'react'
import { cn } from '@/lib/utils'

// A titled part of a settings page (Settings, Organisation, Integrations): its <h2> and
// description on the left, its controls on the right (stacked on narrow screens), and a line
// between one section and the next.
//   tone "danger": leaving, deleting and other things that can't be undone.
//   stacked: the title (optional) and description above the content, which takes the full width:
//     for a table or list, such as the back office's (whose tab already names it).
export function Section({
  title,
  description,
  children,
  tone,
  stacked,
}: {
  title?: string
  description?: ReactNode
  children: ReactNode
  tone?: 'danger'
  stacked?: boolean
}) {
  const heading = (title || description) && (
    <div className="space-y-1">
      {title && <h2 className={cn('text-base font-semibold', tone === 'danger' && 'text-destructive')}>{title}</h2>}
      {description && <p className="max-w-prose text-sm text-pretty text-muted-foreground">{description}</p>}
    </div>
  )
  return (
    <section
      className={cn(
        'border-t pt-8 first:border-t-0 first:pt-0',
        stacked ? 'space-y-4' : 'grid gap-x-10 gap-y-4 md:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]',
      )}
    >
      {heading}
      <div className="min-w-0">{children}</div>
    </section>
  )
}
