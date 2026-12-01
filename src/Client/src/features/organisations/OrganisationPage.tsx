import { useState, type FormEvent } from 'react'
import { Outlet, useNavigate } from 'react-router'
import { useMutation } from '@tanstack/react-query'
import { downloadFile } from '../../lib/download'
import { useMe } from '../account/accountQueries'
import { PicturePicker } from '../account/PicturePicker'
import { OrganisationAvatar, UserAvatar } from '../account/UserAvatar'
import { BillingSection } from '../billing/BillingSection'
import {
  canManageMembers,
  organisationTabs,
  roles,
  useChangeRole,
  useCreateOrganisation,
  useCurrentOrganisation,
  useDeleteOrganisation,
  useInvitations,
  useInvite,
  useMembers,
  useRemoveMember,
  useRemoveLogo,
  useRenameOrganisation,
  useRequireTwoFactor,
  useRevokeInvitation,
  useUploadLogo,
  useOrganisation,
  type OrganisationRole,
} from './organisationQueries'
import { Button } from '@/components/ui/button'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { Input } from '@/components/ui/input'
import { Section } from '../../components/Section'
import { Page } from '../../components/Page'
import { SuccessText } from '../../components/Messages'
import { Badge } from '@/components/ui/badge'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'
import { Reveal, RevealActions } from '../../components/Reveal'

function Problem({ error }: { error: Error | null }) {
  return error ? <p role="alert" className="text-sm text-destructive">{error.message}</p> : null
}

// /organisation and the pages under it: the current organisation's name and logo above its tabs.
// What each role may do is enforced by the API; the pages only hide what the user can't do.
export function OrganisationLayout() {
  const organisation = useCurrentOrganisation()
  if (organisation.isPending)
    return (
      <Page>
        <p className="text-muted-foreground">Loading…</p>
      </Page>
    )
  if (organisation.isError)
    return (
      <Page>
        <Problem error={organisation.error} />
      </Page>
    )

  return (
    // Keyed by organisation, so the forms start afresh after switching.
    <Page
      key={organisation.data.id}
      title={
        <>
          <OrganisationAvatar size="lg" name={organisation.data.name} logoUrl={organisation.data.logoUrl} />
          {organisation.data.name}
        </>
      }
      tabs={{ label: 'Organisation', items: organisationTabs(organisation.data.role) }}
    >
      <Outlet context={organisation.data} />
    </Page>
  )
}

// /organisation: its name and logo, what it asks of members, its data, and leaving or deleting it.
export function GeneralSettings() {
  const organisation = useOrganisation()
  const role = organisation.role
  return (
    <>
      {role === 'Owner' && <RenameSection name={organisation.name} />}
      {canManageMembers(role) && <LogoSection name={organisation.name} logoUrl={organisation.logoUrl} />}
      {role === 'Owner' && <TwoFactorRequirementSection required={organisation.requireTwoFactor} />}
      {role === 'Owner' && <OrganisationDataSection />}
      <LeaveOrDeleteSection isOwner={role === 'Owner'} name={organisation.name} />
    </>
  )
}

// /organisation/members: who's in it, with their roles, and inviting more.
export function MemberSettings() {
  const { role } = useOrganisation()
  return (
    <>
      <MembersSection myRole={role} />
      {canManageMembers(role) && <InvitationsSection myRole={role} />}
    </>
  )
}

// /organisation/billing: its plan, usage and payments.
export function BillingSettings() {
  return <BillingSection />
}

// /organisation/new: another organisation, owned by the user, who then works in it.
export function NewOrganisationPage() {
  return (
    <Page title="New organisation" description="For a team or client of your own: you'll be its owner, and can invite others into it.">
      <CreateSection />
    </Page>
  )
}

// Owners: everything stored for the organisation, as a JSON file (for a customer moving elsewhere).
function OrganisationDataSection() {
  const download = useMutation({ mutationFn: () => downloadFile('/api/organisation/export', 'organisation-data.json') })
  return (
    <Section title="Organisation data" description="Download everything stored for this organisation: its Todos, members, billing and integrations (never keys or secrets).">
      <Problem error={download.error} />
      <Button variant="outline" disabled={download.isPending} onClick={() => download.mutate()}>
        Download organisation data
      </Button>
    </Section>
  )
}

// Owners and admins set the logo shown in the switcher and on this page.
function LogoSection({ name, logoUrl }: { name: string; logoUrl: string | null }) {
  const upload = useUploadLogo()
  const remove = useRemoveLogo()
  return (
    <Section title="Logo" description="Shown in the switcher and at the top of these pages.">
      <PicturePicker
        label="logo"
        preview={<OrganisationAvatar size="lg" className="size-16" name={name} logoUrl={logoUrl} />}
        hasPicture={!!logoUrl}
        upload={upload}
        remove={remove}
        help="A square picture works best. Without one, the organisation's initials are shown."
      />
    </Section>
  )
}

// Owners: require two-factor authentication of every member (the API refuses the owner who
// hasn't got it themselves). The members list shows who has it.
function TwoFactorRequirementSection({ required }: { required: boolean }) {
  const change = useRequireTwoFactor()
  return (
    <Section
      title="Two-factor authentication"
      description="Only let in members who have two-factor authentication on (or sign in only with passkeys). Members without it lose access straight away, and are asked to turn it on in their Settings."
    >
      <div className="flex items-center gap-2">
        <Checkbox
          id="require-two-factor"
          checked={required}
          disabled={change.isPending}
          onCheckedChange={(checked) => change.mutate(checked === true)}
        />
        <Label htmlFor="require-two-factor">Require two-factor authentication for every member</Label>
      </div>
      <Problem error={change.error} />
    </Section>
  )
}

function RenameSection({ name }: { name: string }) {
  const rename = useRenameOrganisation()
  const [value, setValue] = useState(name)
  return (
    <Section title="Name" description="Shown to everyone in the organisation, and in the switcher.">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault()
          rename.mutate(value)
        }}
        className="flex gap-2"
      >
        <label className="sr-only" htmlFor="organisation-name">Organisation name</label>
        <Input id="organisation-name" required maxLength={100} value={value} onChange={(e) => setValue(e.target.value)} />
        <Button type="submit" variant="outline" disabled={rename.isPending}>Rename</Button>
      </form>
      <Problem error={rename.error} />
    </Section>
  )
}

function MembersSection({ myRole }: { myRole: string }) {
  const members = useMembers()
  const me = useMe()
  const changeRole = useChangeRole()
  const remove = useRemoveMember()

  // Admins manage admins and members; only owners manage owners (and make owners).
  const canManage = (role: string) => canManageMembers(myRole) && (role !== 'Owner' || myRole === 'Owner')
  const assignable = roles.filter((r) => r !== 'Owner' || myRole === 'Owner')

  return (
    <Section title="Everyone" description="Who works in this organisation, and their roles.">
      {members.isPending && <p className="text-muted-foreground">Loading…</p>}
      <Problem error={members.error ?? changeRole.error ?? (remove.variables?.leaving ? null : remove.error)} />
      <ul className="divide-y divide-border">
        {members.data?.map((member) => (
          <li key={member.userId} className="flex items-center justify-between gap-4 py-2 text-sm">
            <span className="flex items-center gap-2">
              <UserAvatar size="sm" email={member.email} name={member.displayName} pictureUrl={member.pictureUrl} />
              <span>
                {member.displayName || member.email}
                {member.userId === me.data?.userId && <span className="text-muted-foreground"> (you)</span>}
                {member.twoFactorEnabled && (
                  <Badge variant="outline" className="ml-2">
                    2FA<span className="sr-only">: two-factor authentication is on</span>
                  </Badge>
                )}
              </span>
            </span>
            <span className="flex items-center gap-3">
              {canManage(member.role) && member.userId !== me.data?.userId ? (
                <>
                  <label className="sr-only" htmlFor={`role-${member.userId}`}>Role of {member.email}</label>
                  <NativeSelect
                    id={`role-${member.userId}`}
                    value={member.role}
                    onChange={(e) => changeRole.mutate({ userId: member.userId, role: e.target.value as OrganisationRole })}
                  >
                    {assignable.map((r) => <NativeSelectOption key={r}>{r}</NativeSelectOption>)}
                  </NativeSelect>
                  <Button variant="link" size="sm" type="button" className="h-auto px-0" onClick={() => remove.mutate({ userId: member.userId, leaving: false })}>
                    Remove
                  </Button>
                </>
              ) : (
                <span className="text-muted-foreground">{member.role}</span>
              )}
            </span>
          </li>
        ))}
      </ul>
    </Section>
  )
}

function InvitationsSection({ myRole }: { myRole: string }) {
  const invitations = useInvitations(true)
  const invite = useInvite()
  const revoke = useRevokeInvitation()
  const [email, setEmail] = useState('')
  const [role, setRole] = useState<OrganisationRole>('Member')

  function send(event: FormEvent) {
    event.preventDefault()
    invite.mutate({ email, role }, { onSuccess: () => setEmail('') })
  }

  return (
    <Section title="Invite people" description="They get an email with a link to join.">
      <form onSubmit={send} className="flex flex-wrap gap-2">
        <label className="sr-only" htmlFor="invite-email">Email to invite</label>
        <Input id="invite-email" type="email" required placeholder="name@example.com" value={email} onChange={(e) => setEmail(e.target.value)} className="min-w-56 flex-1" />
        <label className="sr-only" htmlFor="invite-role">Role</label>
        <NativeSelect id="invite-role" value={role} onChange={(e) => setRole(e.target.value as OrganisationRole)}>
          {roles.filter((r) => r !== 'Owner' || myRole === 'Owner').map((r) => <NativeSelectOption key={r}>{r}</NativeSelectOption>)}
        </NativeSelect>
        <Button type="submit" disabled={invite.isPending}>Invite</Button>
      </form>
      {invite.isSuccess && <SuccessText className="mt-2">Invitation sent.</SuccessText>}
      <Problem error={invite.error ?? revoke.error} />
      {invitations.data && invitations.data.length > 0 && (
        <>
          <h3 className="mt-6 mb-2 text-sm font-semibold text-muted-foreground">Waiting to join</h3>
          <ul className="divide-y divide-border">
            {invitations.data.map((invitation) => (
              <li key={invitation.id} className="flex items-center justify-between py-2 text-sm">
                <span>
                  {invitation.email} <span className="text-muted-foreground">({invitation.role})</span>
                </span>
                <Button variant="link" size="sm" type="button" className="h-auto px-0" onClick={() => revoke.mutate(invitation.id)}>
                  Revoke
                </Button>
              </li>
            ))}
          </ul>
        </>
      )}
    </Section>
  )
}

function CreateSection() {
  const create = useCreateOrganisation()
  const navigate = useNavigate()
  const [name, setName] = useState('')
  return (
    <Section title="Name" description="You can change it later, and add a logo.">
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault()
          create.mutate(name, { onSuccess: () => { setName(''); void navigate('/organisation') } })
        }}
        className="flex gap-2"
      >
        <label className="sr-only" htmlFor="new-organisation">New organisation name</label>
        <Input id="new-organisation" required maxLength={100} placeholder="Name" value={name} onChange={(e) => setName(e.target.value)} />
        <Button type="submit" disabled={create.isPending}>Create</Button>
      </form>
      <Problem error={create.error} />
    </Section>
  )
}

function LeaveOrDeleteSection({ isOwner, name }: { isOwner: boolean; name: string }) {
  const me = useMe()
  const leave = useRemoveMember()
  const remove = useDeleteOrganisation()
  const navigate = useNavigate()
  const [confirm, setConfirm] = useState('')
  const done = { onSuccess: () => void navigate('/todos') }
  // An organisation always keeps an owner (the API refuses otherwise): its only one can't leave.
  const members = useMembers()
  const soleOwner = isOwner && (members.data?.filter((m) => m.role === 'Owner').length ?? 0) <= 1

  return (
    <Section title="Leave or delete" tone="danger" description={isOwner ? 'Leaving takes away your access. Deleting removes the organisation and its data for everyone.' : 'Leaving takes away your access to it.'}>
      <div className="flex flex-wrap items-start gap-3">
        {soleOwner ? (
          <p className="w-full text-sm text-muted-foreground">
            You&apos;re its only owner, so you can&apos;t leave it: make someone else an owner first, or delete it.
          </p>
        ) : (
          <Reveal label={`Leave ${name}`} adds={false} tone="danger">
            {(close) => (
              <div className="space-y-3">
                <p className="text-sm">You&apos;ll lose access to {name} and its data straight away, until someone invites you back.</p>
                <RevealActions close={close}>
                  <Button
                    variant="destructive"
                    type="button"
                    disabled={!me.data || leave.isPending}
                    onClick={() => me.data && leave.mutate({ userId: me.data.userId, leaving: true }, done)}
                  >
                    Leave {name}
                  </Button>
                </RevealActions>
                <Problem error={leave.error} />
              </div>
            )}
          </Reveal>
        )}
        {isOwner && (
          <Reveal label="Delete organisation" adds={false} tone="danger">
            {(close) => (
              <form
                onSubmit={(e: FormEvent) => {
                  e.preventDefault()
                  remove.mutate(undefined, done)
                }}
                className="space-y-3"
              >
                <label className="block text-sm" htmlFor="confirm-delete">
                  To delete {name} and all its data for everyone, type its name:
                </label>
                <Input id="confirm-delete" value={confirm} onChange={(e) => setConfirm(e.target.value)} />
                <RevealActions close={close}>
                  <Button variant="destructive" type="submit" disabled={confirm !== name || remove.isPending}>
                    Delete organisation
                  </Button>
                </RevealActions>
                <Problem error={remove.error} />
              </form>
            )}
          </Reveal>
        )}
      </div>
    </Section>
  )
}
