import { useId, useState, type FormEvent, type ReactNode } from 'react'
import type { components } from '../../lib/api/schema'
import { useMe } from '../account/accountQueries'
import { UserAvatar } from '../account/UserAvatar'
import { useAdminUsers, useEndSessions, useInviteUser, useLockUser, useResendConfirmation, useSetRoles, useTurnOffTwoFactor } from './adminQueries'
import { Pager } from './Pager'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Badge } from '@/components/ui/badge'
import { Section } from '../../components/Section'
import { SuccessText } from '../../components/Messages'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'
import { Reveal, RevealActions } from '../../components/Reveal'

export type AdminUser = components['schemas']['AdminUser']

function RoleCheckboxes({
  allRoles,
  selected,
  onChange,
  disabled,
  locked,
}: {
  allRoles: string[]
  selected: string[]
  onChange: (roles: string[]) => void
  disabled?: boolean
  // Roles that can't be changed here (an admin's own Admin role, so they can't lock themselves out).
  locked?: string[]
}) {
  const id = useId()
  return (
    <div className="flex flex-wrap gap-3">
      {allRoles.map((role) => (
        <div key={role} className="flex items-center gap-1.5">
          <Checkbox
            id={`${id}-${role}`}
            checked={selected.includes(role)}
            disabled={disabled || locked?.includes(role)}
            title={locked?.includes(role) ? `You can't remove your own ${role} role` : undefined}
            onCheckedChange={(checked) => onChange(checked === true ? [...selected, role] : selected.filter((r) => r !== role))}
          />
          <Label htmlFor={`${id}-${role}`}>{role}</Label>
        </div>
      ))}
    </div>
  )
}

function InviteForm({ allRoles }: { allRoles: string[] }) {
  const invite = useInviteUser()
  const [email, setEmail] = useState('')
  const [roles, setRoles] = useState<string[]>([])
  const [sentTo, setSentTo] = useState<string | null>(null)

  function submit(event: FormEvent, close: () => void) {
    event.preventDefault()
    invite.mutate(
      { email, roles },
      {
        onSuccess: () => {
          setSentTo(email)
          setEmail('')
          setRoles([])
          close()
        },
      },
    )
  }

  return (
    <div className="space-y-3">
      {invite.isSuccess && sentTo && <SuccessText>Invitation sent to {sentTo}.</SuccessText>}
      <Reveal label="Invite someone">
        {(close) => (
          <form aria-label="Invite someone" onSubmit={(e) => submit(e, close)} className="space-y-3">
            <p className="text-sm text-muted-foreground">They get an email with a link to choose a password.</p>
            <Input type="email" required placeholder="Email" aria-label="Email" value={email} onChange={(event) => setEmail(event.target.value)} />
            <RoleCheckboxes allRoles={allRoles} selected={roles} onChange={setRoles} />
            {invite.error && <p role="alert" className="text-sm text-destructive">{invite.error.message}</p>}
            <RevealActions close={close}>
              <Button type="submit" disabled={invite.isPending}>
                Send invitation
              </Button>
            </RevealActions>
          </form>
        )}
      </Reveal>
    </div>
  )
}

function Status({ user }: { user: AdminUser }) {
  const [label, variant] = user.lockedByAdmin
    ? (['Locked', 'destructive'] as const)
    : user.lockedUntil
      ? (['Locked out (failed logins)', 'destructive'] as const)
      : user.invitationPending
        ? (['Invited', 'outline'] as const)
        : !user.emailConfirmed
          ? (['Unconfirmed', 'secondary'] as const)
          : (['Active', 'default'] as const)
  return <Badge variant={variant}>{label}</Badge>
}

function UserRow({
  user,
  allRoles,
  isSelf,
  details,
}: {
  user: AdminUser
  allRoles: string[]
  isSelf: boolean
  details?: (user: AdminUser) => ReactNode
}) {
  const lock = useLockUser()
  const setRoles = useSetRoles()
  const endSessions = useEndSessions()
  const resend = useResendConfirmation()
  const turnOffTwoFactor = useTurnOffTwoFactor()
  const locked = user.lockedUntil !== null
  const error = lock.error ?? setRoles.error ?? endSessions.error ?? resend.error ?? turnOffTwoFactor.error

  return (
    <li className="flex items-start gap-3 py-3 sm:gap-4">
      <UserAvatar email={user.email} name={user.displayName} pictureUrl={user.pictureUrl} />
      <div className="min-w-0 flex-1 space-y-1">
        <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
          <span className="min-w-0 truncate text-sm font-medium">{user.email}</span>
          <Status user={user} />
          {user.twoFactorEnabled && <Badge variant="outline" title="Two-factor authentication is on">2FA</Badge>}
        </div>
        {user.displayName && <div className="truncate text-sm text-muted-foreground">{user.displayName}</div>}
        {error && <p role="alert" className="text-sm text-destructive">{error.message}</p>}
        {endSessions.isSuccess && <p role="status" className="text-sm text-muted-foreground">Signed out everywhere.</p>}
        {resend.isSuccess && <p role="status" className="text-sm text-muted-foreground">Confirmation email sent.</p>}
        {turnOffTwoFactor.isSuccess && <p role="status" className="text-sm text-muted-foreground">Two-factor authentication turned off.</p>}
        {details?.(user)}
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
          <RoleCheckboxes
            allRoles={allRoles}
            selected={user.roles}
            disabled={setRoles.isPending}
            locked={isSelf ? ['Admin'] : undefined}
            onChange={(roles) => setRoles.mutate({ id: user.id, roles })}
          />
          <Button variant="link" size="sm" className="h-auto px-0" disabled={endSessions.isPending} onClick={() => endSessions.mutate(user.id)}>
            End sessions
          </Button>
          {!user.emailConfirmed && !user.invitationPending && (
            <Button variant="link" size="sm" className="h-auto px-0" disabled={resend.isPending} onClick={() => resend.mutate(user.id)}>
              Resend confirmation
            </Button>
          )}
          {user.twoFactorEnabled && (
            <Button
              variant="link"
              size="sm"
              className="h-auto px-0"
              disabled={turnOffTwoFactor.isPending}
              title="For someone who lost their phone and their recovery codes. Check it's really them first."
              onClick={() => turnOffTwoFactor.mutate(user.id)}
            >
              Turn off two-factor
            </Button>
          )}
        </div>
      </div>
      <Button
        variant="outline"
        size="sm"
        type="button"
        disabled={isSelf || lock.isPending}
        title={isSelf ? "You can't lock your own account" : undefined}
        onClick={() => lock.mutate({ id: user.id, lock: !locked })}
        className="w-20 shrink-0"
      >
        {locked ? 'Unlock' : 'Lock'}
      </Button>
    </li>
  )
}

// The back office's users: their roles and locks, signing them out, and invitations. details:
// more about each user (with organisations, the organisations they're in).
export function AdminPage({ details }: { details?: (user: AdminUser) => ReactNode } = {}) {
  const me = useMe()
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const users = useAdminUsers(search, page)
  const allRoles = users.data?.allRoles ?? []
  const total = Number(users.data?.total ?? 0)

  return (
    <Section stacked description="Everyone with an account: their roles, sign-ins and locks.">
        <div className="mb-4">
          <InviteForm allRoles={allRoles} />
        </div>
        <Input
          type="search"
          placeholder="Search by email"
          value={search}
          onChange={(event) => {
            setSearch(event.target.value)
            setPage(1)
          }}
          className="mb-2 w-full"
        />
        {users.isPending && <p className="text-muted-foreground">Loading…</p>}
        {users.isError && <p role="alert" className="text-sm text-destructive">{users.error.message}</p>}
        {users.data && (
          <>
            <ul className="divide-y divide-border">
              {users.data.users.map((user) => (
                <UserRow key={user.id} user={user} allRoles={allRoles} isSelf={user.id === me.data?.userId} details={details} />
              ))}
            </ul>
            {users.data.users.length === 0 && <p className="py-3 text-sm text-muted-foreground">No users found.</p>}
            <Pager total={total} noun="user" page={page} pageSize={users.data.pageSize} onChange={setPage} />
          </>
        )}
    </Section>
  )
}
