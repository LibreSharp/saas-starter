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
    title: 'Everyone sees the same list',
    text: 'Add or tick off a todo and it changes on every open screen at once, with no reloading.',
  },
  {
    icon: BellRingIcon,
    title: 'Reminders that arrive',
    text: "Set a time on a todo and you'll be reminded when it comes round.",
  },
  {
    icon: PaperclipIcon,
    title: 'Files where the work is',
    text: 'Attach the document or picture a todo is about, so nobody has to go looking for it.',
  },
]

const has = (path: string) => pages.some((page) => page.path === path)

export function HomePage() {
  const state = useLocation().state as HomeLocationState | null
  // The ways in this app has: an account (with a trial when there's pricing), or straight in.
  const signUp = has('/register')
  const pricing = has('/pricing')

  return (
    <div className="mx-auto max-w-3xl px-6 py-16 sm:py-24">
      {state?.notice && <Notice className="mb-8">{state.notice}</Notice>}
      <h1 className="max-w-2xl text-4xl font-semibold tracking-tight text-balance sm:text-5xl">
        Get things done together, without the chasing
      </h1>
      <p className="mt-5 max-w-xl text-lg text-pretty text-muted-foreground">
        One shared list for your team, with reminders and files, that updates for everyone the moment it changes.
      </p>
      <div className="mt-8 flex flex-wrap gap-3">
        <Button asChild size="lg">
          <Link to={signUp ? '/register' : '/todos'}>{signUp ? (pricing ? 'Start your free trial' : 'Create your account') : 'Open your todos'}</Link>
        </Button>
        {pricing && (
          <Button asChild size="lg" variant="outline">
            <Link to="/pricing">See pricing</Link>
          </Button>
        )}
      </div>
      <ul className="mt-16 grid gap-8 border-t pt-10 sm:grid-cols-3 sm:gap-6">
        {benefits.map(({ icon: Icon, title, text }) => (
          <li key={title}>
            <Icon aria-hidden="true" className="size-5 text-primary" />
            <h2 className="mt-3 font-medium">{title}</h2>
            <p className="mt-1 text-sm text-pretty text-muted-foreground">{text}</p>
          </li>
        ))}
      </ul>
    </div>
  )
}
