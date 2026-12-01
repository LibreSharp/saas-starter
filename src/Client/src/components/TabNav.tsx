import { NavLink } from 'react-router'
import { cn } from '@/lib/utils'

export interface Tab {
  to: string
  label: string
  // Highlighted only on exactly this URL, not the pages under it (the first tab, usually).
  end?: boolean
}

// A page's sub-pages, as tabs under its heading (Settings, Organisation, Admin). Each tab is a
// URL, so it can be linked to and survives a reload. On a narrow screen the row scrolls sideways
// rather than wrapping.
export function TabNav({ label, tabs }: { label: string; tabs: Tab[] }) {
  return (
    // On a narrow screen the right edge fades out, a cue that the row scrolls (with room at its end
    // to scroll the last tab clear of the fade).
    <nav
      aria-label={label}
      className="-mx-4 -mt-2 mb-8 overflow-x-auto px-4 max-sm:pr-10 max-sm:[mask-image:linear-gradient(to_right,black_calc(100%-2.5rem),transparent)] sm:mx-0 sm:px-0"
    >
      <div className="flex min-w-max gap-1 border-b">
        {tabs.map((tab) => (
          <NavLink
            key={tab.to}
            to={tab.to}
            end={tab.end}
            className={({ isActive }) =>
              cn(
                '-mb-px border-b-2 px-3 py-2 text-sm whitespace-nowrap transition-colors',
                isActive ? 'border-primary font-medium text-foreground' : 'border-transparent text-muted-foreground hover:text-foreground',
              )
            }
          >
            {tab.label}
          </NavLink>
        ))}
      </div>
    </nav>
  )
}
