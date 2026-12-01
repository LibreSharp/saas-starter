import type { ReactNode } from 'react'
import { cn } from '@/lib/utils'
import { TabNav, type Tab } from './TabNav'

// The frame of a page inside the app: its heading (with an optional description and actions on
// the right) above its content, at one of two widths. Every page starts at the same left edge, next
// to the sidebar; only how far it reaches to the right differs.
//   width "default": forms and settings. "wide": tables and dashboards (the back office).
//   tabs: the page's sub-pages, under the heading (TabNav); each one's content is the children,
//     usually <Outlet /> in a layout route (see features/account/SettingsLayout.tsx).
// Start a new page of your own with it:
//   <Page title="Projects" description="…" actions={<Button>New project</Button>}>…</Page>
export function Page({
  title,
  description,
  actions,
  width = 'default',
  tabs,
  children,
}: {
  title?: ReactNode
  description?: ReactNode
  actions?: ReactNode
  width?: 'default' | 'wide'
  tabs?: { label: string; items: Tab[] }
  children: ReactNode
}) {
  return (
    <div className={cn('w-full px-4 py-8 sm:px-6 md:px-10 md:py-10', width === 'wide' ? 'max-w-6xl' : 'max-w-4xl')}>
      {title && <PageHeader title={title} description={description} actions={actions} />}
      {tabs && <TabNav label={tabs.label} tabs={tabs.items} />}
      <div className="space-y-8">{children}</div>
    </div>
  )
}

export function PageHeader({ title, description, actions }: { title: ReactNode; description?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="mb-8 flex flex-wrap items-end justify-between gap-x-6 gap-y-3">
      <div className="min-w-0 space-y-1">
        <h1 className="flex items-center gap-3 text-2xl font-semibold tracking-tight text-balance">{title}</h1>
        {description && <p className="max-w-prose text-sm text-muted-foreground">{description}</p>}
      </div>
      {actions && <div className="flex shrink-0 flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}
