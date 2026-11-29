import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Section } from '../../components/Section'
import { describeDevice } from '../../lib/userAgent'
import { useSessions, useSignOutSession } from './accountQueries'

const description =
  'Where you’re signed in. Sign out a device you don’t recognise, or one you no longer use; it stops working within a few minutes.'

// Settings: the user's sessions (one per sign-in on a device), and signing them out.
export function SessionsSection() {
  const sessions = useSessions()
  const signOut = useSignOutSession()

  if (sessions.isPending) return <Section title="Sessions"><p className="text-muted-foreground">Loading…</p></Section>
  if (sessions.isError) return <Section title="Sessions"><p role="alert" className="text-sm text-destructive">{sessions.error.message}</p></Section>

  const others = sessions.data.filter((session) => !session.current)

  return (
    <Section title="Sessions" description={description}>
      <ul aria-label="Sessions" className="mb-4 divide-y divide-border">
        {sessions.data.map((session) => (
          <li key={session.id} className="flex items-center justify-between gap-4 py-2 text-sm">
            <div>
              <div className="flex items-center gap-2">
                <span className="font-medium">{describeDevice(session.userAgent)}</span>
                {session.current && <Badge variant="secondary">This device</Badge>}
              </div>
              <div className="text-muted-foreground">
                Signed in {new Date(session.startedAt).toLocaleDateString()} · last active {new Date(session.lastActiveAt).toLocaleString()}
              </div>
            </div>
            {!session.current && (
              <Button variant="outline" size="sm" type="button" disabled={signOut.isPending} onClick={() => signOut.mutate(session.id)}>
                Sign out
              </Button>
            )}
          </li>
        ))}
      </ul>
      {signOut.error && <p role="alert" className="mb-3 text-sm text-destructive">{signOut.error.message}</p>}
      {others.length > 0 && (
        <Button variant="outline" type="button" disabled={signOut.isPending} onClick={() => signOut.mutate('others')}>
          Sign out everywhere else
        </Button>
      )}
    </Section>
  )
}
