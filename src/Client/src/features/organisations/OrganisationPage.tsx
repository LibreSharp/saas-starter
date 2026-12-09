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
  useAllowAiAssistants,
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
import { useTranslation } from 'react-i18next'

function Problem({ error }: { error: Error | null }) {
  return error ? <p role="alert" className="text-sm text-destructive">{error.message}</p> : null
}

// /organisation and the pages under it: the current organisation's name and logo above its tabs.
// What each role may do is enforced by the API; the pages only hide what the user can't do.
export function OrganisationLayout() {
  const { t } = useTranslation()
  const organisation = useCurrentOrganisation()
  if (organisation.isPending)
    return (
      <Page>
        <p className="text-muted-foreground">{t('common.loading')}</p>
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
      tabs={{ label: t('organisation.title'), items: organisationTabs(organisation.data.role, t) }}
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
      {role === 'Owner' && <AiAssistantsSection allowed={organisation.allowAiAssistants} />}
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
  const { t } = useTranslation()
  return (
    <Page title={t('organisation.newTitle')} description={t('organisation.newDescription')}>
      <CreateSection />
    </Page>
  )
}

// Owners: everything stored for the organisation, as a JSON file (for a customer moving elsewhere).
function OrganisationDataSection() {
  const { t } = useTranslation()
  const download = useMutation({ mutationFn: () => downloadFile('/api/organisation/export', 'organisation-data.json') })
  return (
    <Section title={t('organisation.dataTitle')} description={t('organisation.dataDescription')}>
      <Problem error={download.error} />
      <Button variant="outline" disabled={download.isPending} onClick={() => download.mutate()}>
        {t('organisation.dataDownload')}
      </Button>
    </Section>
  )
}

// Owners and admins set the logo shown in the switcher and on this page.
function LogoSection({ name, logoUrl }: { name: string; logoUrl: string | null }) {
  const { t } = useTranslation()
  const upload = useUploadLogo()
  const remove = useRemoveLogo()
  return (
    <Section title={t('organisation.logo')} description={t('organisation.logoDescription')}>
      <PicturePicker
        label={t('organisation.logoLabel')}
        preview={<OrganisationAvatar size="lg" className="size-16" name={name} logoUrl={logoUrl} />}
        hasPicture={!!logoUrl}
        upload={upload}
        remove={remove}
        help={t('organisation.logoHelp')}
      />
    </Section>
  )
}

// Owners: require two-factor authentication of every member (the API refuses the owner who
// hasn't got it themselves). The members list shows who has it.
function TwoFactorRequirementSection({ required }: { required: boolean }) {
  const { t } = useTranslation()
  const change = useRequireTwoFactor()
  return (
    <Section
      title={t('twoFactor.title')}
      description={t('organisation.requireTwoFactorDescription')}
    >
      <div className="flex items-center gap-2">
        <Checkbox
          id="require-two-factor"
          checked={required}
          disabled={change.isPending}
          onCheckedChange={(checked) => change.mutate(checked === true)}
        />
        <Label htmlFor="require-two-factor">{t('organisation.requireTwoFactor')}</Label>
      </div>
      <Problem error={change.error} />
    </Section>
  )
}

// Owners: let AI assistants (Claude, ChatGPT and other MCP clients) reach the organisation's data,
// by API key or as a connected app. API keys keep working elsewhere when this is off.
function AiAssistantsSection({ allowed }: { allowed: boolean }) {
  const { t } = useTranslation()
  const change = useAllowAiAssistants()
  return (
    <Section title={t('organisation.aiAssistants')} description={t('organisation.aiAssistantsDescription')}>
      <div className="flex items-center gap-2">
        <Checkbox
          id="allow-ai-assistants"
          checked={allowed}
          disabled={change.isPending}
          onCheckedChange={(checked) => change.mutate(checked === true)}
        />
        <Label htmlFor="allow-ai-assistants">{t('organisation.allowAiAssistants')}</Label>
      </div>
      <Problem error={change.error} />
    </Section>
  )
}

function RenameSection({ name }: { name: string }) {
  const { t } = useTranslation()
  const rename = useRenameOrganisation()
  const [value, setValue] = useState(name)
  return (
    <Section title={t('organisation.name')} description={t('organisation.nameDescription')}>
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault()
          rename.mutate(value)
        }}
        className="flex gap-2"
      >
        <label className="sr-only" htmlFor="organisation-name">{t('organisation.nameLabel')}</label>
        <Input id="organisation-name" required maxLength={100} value={value} onChange={(e) => setValue(e.target.value)} />
        <Button type="submit" variant="outline" disabled={rename.isPending}>{t('common.rename')}</Button>
      </form>
      <Problem error={rename.error} />
    </Section>
  )
}

function MembersSection({ myRole }: { myRole: string }) {
  const { t } = useTranslation()
  const members = useMembers()
  const me = useMe()
  const changeRole = useChangeRole()
  const remove = useRemoveMember()

  // Admins manage admins and members; only owners manage owners (and make owners).
  const canManage = (role: string) => canManageMembers(myRole) && (role !== 'Owner' || myRole === 'Owner')
  const assignable = roles.filter((r) => r !== 'Owner' || myRole === 'Owner')

  return (
    <Section title={t('organisation.everyone')} description={t('organisation.everyoneDescription')}>
      {members.isPending && <p className="text-muted-foreground">{t('common.loading')}</p>}
      <Problem error={members.error ?? changeRole.error ?? (remove.variables?.leaving ? null : remove.error)} />
      <ul className="divide-y divide-border">
        {members.data?.map((member) => (
          <li key={member.userId} className="flex items-center justify-between gap-4 py-2 text-sm">
            <span className="flex items-center gap-2">
              <UserAvatar size="sm" email={member.email} name={member.displayName} pictureUrl={member.pictureUrl} />
              <span>
                {member.displayName || member.email}
                {member.userId === me.data?.userId && <span className="text-muted-foreground"> {t('organisation.you')}</span>}
                {member.twoFactorEnabled && (
                  <Badge variant="outline" className="ml-2">
                    2FA<span className="sr-only">: {t('organisation.twoFactorOn')}</span>
                  </Badge>
                )}
              </span>
            </span>
            <span className="flex items-center gap-3">
              {canManage(member.role) && member.userId !== me.data?.userId ? (
                <>
                  <label className="sr-only" htmlFor={`role-${member.userId}`}>{t('organisation.roleOf', { email: member.email })}</label>
                  <NativeSelect
                    id={`role-${member.userId}`}
                    value={member.role}
                    onChange={(e) => changeRole.mutate({ userId: member.userId, role: e.target.value as OrganisationRole })}
                  >
                    {assignable.map((r) => <NativeSelectOption key={r} value={r}>{t(`roles.${r}`)}</NativeSelectOption>)}
                  </NativeSelect>
                  <Button variant="link" size="sm" type="button" className="h-auto px-0" onClick={() => remove.mutate({ userId: member.userId, leaving: false })}>
                    {t('common.remove')}
                  </Button>
                </>
              ) : (
                <span className="text-muted-foreground">{t(`roles.${member.role}`, { defaultValue: member.role })}</span>
              )}
            </span>
          </li>
        ))}
      </ul>
    </Section>
  )
}

function InvitationsSection({ myRole }: { myRole: string }) {
  const { t } = useTranslation()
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
    <Section title={t('organisation.invite')} description={t('organisation.inviteDescription')}>
      <form onSubmit={send} className="flex flex-wrap gap-2">
        <label className="sr-only" htmlFor="invite-email">{t('organisation.inviteEmail')}</label>
        <Input id="invite-email" type="email" required placeholder="name@example.com" value={email} onChange={(e) => setEmail(e.target.value)} className="min-w-56 flex-1" />
        <label className="sr-only" htmlFor="invite-role">{t('organisation.role')}</label>
        <NativeSelect id="invite-role" value={role} onChange={(e) => setRole(e.target.value as OrganisationRole)}>
          {roles.filter((r) => r !== 'Owner' || myRole === 'Owner').map((r) => <NativeSelectOption key={r} value={r}>{t(`roles.${r}`)}</NativeSelectOption>)}
        </NativeSelect>
        <Button type="submit" disabled={invite.isPending}>{t('organisation.inviteButton')}</Button>
      </form>
      {invite.isSuccess && <SuccessText className="mt-2">{t('organisation.inviteSent')}</SuccessText>}
      <Problem error={invite.error ?? revoke.error} />
      {invitations.data && invitations.data.length > 0 && (
        <>
          <h3 className="mt-6 mb-2 text-sm font-semibold text-muted-foreground">{t('organisation.waiting')}</h3>
          <ul className="divide-y divide-border">
            {invitations.data.map((invitation) => (
              <li key={invitation.id} className="flex items-center justify-between py-2 text-sm">
                <span>
                  {invitation.email} <span className="text-muted-foreground">({t(`roles.${invitation.role}`, { defaultValue: invitation.role })})</span>
                </span>
                <Button variant="link" size="sm" type="button" className="h-auto px-0" onClick={() => revoke.mutate(invitation.id)}>
                  {t('organisation.revoke')}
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
  const { t } = useTranslation()
  const create = useCreateOrganisation()
  const navigate = useNavigate()
  const [name, setName] = useState('')
  return (
    <Section title={t('organisation.name')} description={t('organisation.createDescription')}>
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault()
          create.mutate(name, { onSuccess: () => { setName(''); void navigate('/organisation') } })
        }}
        className="flex gap-2"
      >
        <label className="sr-only" htmlFor="new-organisation">{t('organisation.newName')}</label>
        <Input id="new-organisation" required maxLength={100} placeholder={t('organisation.namePlaceholder')} value={name} onChange={(e) => setName(e.target.value)} />
        <Button type="submit" disabled={create.isPending}>{t('organisation.create')}</Button>
      </form>
      <Problem error={create.error} />
    </Section>
  )
}

function LeaveOrDeleteSection({ isOwner, name }: { isOwner: boolean; name: string }) {
  const { t } = useTranslation()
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
    <Section title={t('organisation.leaveOrDelete')} tone="danger" description={isOwner ? t('organisation.leaveOrDeleteOwner') : t('organisation.leaveDescription')}>
      <div className="flex flex-wrap items-start gap-3">
        {soleOwner ? (
          <p className="w-full text-sm text-muted-foreground">
            {t('organisation.soleOwner')}
          </p>
        ) : (
          <Reveal label={t('organisation.leave', { name })} adds={false} tone="danger">
            {(close) => (
              <div className="space-y-3">
                <p className="text-sm">{t('organisation.leaveWarning', { name })}</p>
                <RevealActions close={close}>
                  <Button
                    variant="destructive"
                    type="button"
                    disabled={!me.data || leave.isPending}
                    onClick={() => me.data && leave.mutate({ userId: me.data.userId, leaving: true }, done)}
                  >
                    {t('organisation.leave', { name })}
                  </Button>
                </RevealActions>
                <Problem error={leave.error} />
              </div>
            )}
          </Reveal>
        )}
        {isOwner && (
          <Reveal label={t('organisation.delete')} adds={false} tone="danger">
            {(close) => (
              <form
                onSubmit={(e: FormEvent) => {
                  e.preventDefault()
                  remove.mutate(undefined, done)
                }}
                className="space-y-3"
              >
                <label className="block text-sm" htmlFor="confirm-delete">
                  {t('organisation.deleteConfirm', { name })}
                </label>
                <Input id="confirm-delete" value={confirm} onChange={(e) => setConfirm(e.target.value)} />
                <RevealActions close={close}>
                  <Button variant="destructive" type="submit" disabled={confirm !== name || remove.isPending}>
                    {t('organisation.delete')}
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
