import { expect, test } from '@playwright/test'
import { linkFromEmail, logInAsAdmin, newEmail, openFromNav, openTab, password, signUp } from './helpers'

// --Auth saas only (excluded otherwise by template.json): an owner creates an organisation and
// invites a teammate by email; the teammate creates their account from the link, and they share
// the organisation's Todos live, while each keeps their own organisation's apart.
test('a teammate joins from the invitation email and shares the organisation’s todos', async ({ browser }) => {
  const owner = await (await browser.newContext()).newPage()
  await signUp(owner)

  const team = `Team ${Date.now()}`
  // A second organisation, from Settings: with only one there's no switcher yet.
  await openFromNav(owner, 'Settings')
  await openTab(owner, 'Settings', 'Preferences')
  await owner.getByRole('link', { name: 'New organisation' }).click()
  await owner.getByLabel('New organisation name').fill(team)
  await owner.getByRole('button', { name: 'Create' }).click()
  await expect(owner.getByRole('button', { name: `Organisation: ${team}` })).toBeVisible()
  await expect(owner.getByRole('heading', { name: team })).toBeVisible()

  await openTab(owner, 'Organisation', 'Members')

  const teammate = newEmail('teammate')
  await owner.getByLabel('Email to invite').fill(teammate)
  await owner.getByRole('button', { name: 'Invite' }).click()
  await expect(owner.getByText('Invitation sent.')).toBeVisible()

  const guest = await (await browser.newContext()).newPage()
  await guest.goto(await linkFromEmail(teammate, '/join'))
  await expect(guest.getByText(`You're invited to join ${team}`, { exact: false })).toBeVisible()
  await guest.getByLabel('Choose a password').fill(password)
  await guest.getByRole('button', { name: 'Create account and join' }).click()
  await expect(guest.getByRole('heading', { name: 'Todos' })).toBeVisible()

  // The owner is told, under the bell in the sidebar (pushed live).
  await owner.getByRole('button', { name: 'Notifications, 1 unread' }).click()
  await expect(owner.getByRole('menuitem', { name: new RegExp(`${teammate} joined ${team}`) })).toBeVisible()
  await owner.keyboard.press('Escape')

  await openFromNav(owner, 'Todos')
  const title = `Shared todo ${Date.now()}`
  await guest.getByPlaceholder('What needs doing?').fill(title)
  await guest.getByRole('button', { name: 'Add' }).click()
  await expect(owner.getByText(title)).toBeVisible()

  // Back in the owner's own organisation, the team's todo isn't there.
  await owner.getByRole('button', { name: `Organisation: ${team}` }).click()
  await owner.getByRole('menuitemradio').filter({ hasNotText: team }).first().click()
  await expect(owner.getByText('Loading…')).toBeHidden()
  await expect(owner.getByText(title)).toHaveCount(0)
})

test('an admin finds an organisation in the back office and gives it a plan', async ({ browser }) => {
  const owner = await (await browser.newContext()).newPage()
  const email = await signUp(owner)

  const admin = await (await browser.newContext()).newPage()
  await logInAsAdmin(admin)
  await openFromNav(admin, 'Admin')
  await expect(admin.getByText('Monthly recurring revenue')).toBeVisible()
  await admin.getByRole('navigation', { name: 'Admin' }).getByRole('link', { name: 'Organisations' }).click()
  // A new account's organisation is named after it: the part of its email before the @.
  const local = email.split('@')[0]
  const organisation = `${local[0].toUpperCase()}${local.slice(1)}'s organisation`
  await admin.getByPlaceholder('Search by name').fill(organisation)
  await admin.getByRole('link', { name: organisation }).click()
  await expect(admin.getByRole('heading', { name: organisation })).toBeVisible()

  await admin.getByRole('button', { name: 'Change the trial' }).click()
  await expect(admin.getByText(/Done: Pro until/)).toBeVisible()
  await expect(admin.getByRole('cell', { name: 'organisation.grant-plan' })).toBeVisible()
})

test('an owner creates an API key that a script then uses', async ({ browser, request }) => {
  const owner = await (await browser.newContext()).newPage()
  await signUp(owner)

  await openFromNav(owner, 'Organisation')
  await openTab(owner, 'Organisation', 'Integrations')
  await owner.getByRole('button', { name: 'New API key' }).click()
  await owner.getByLabel('Key name').fill('Nightly import')
  await owner.getByLabel('Scope').selectOption('write')
  await owner.getByRole('button', { name: 'Create key' }).click()
  const key = (await owner.getByLabel(/Your new key/).textContent())!

  const title = `From a script ${Date.now()}`
  const created = await request.post('/api/todos', { headers: { Authorization: `Bearer ${key}` }, data: { title } })
  expect(created.status()).toBe(201)

  await openFromNav(owner, 'Todos')
  await expect(owner.getByText(title)).toBeVisible()

  // A key can't reach the account or organisation endpoints.
  expect((await request.get('/api/organisation', { headers: { Authorization: `Bearer ${key}` } })).status()).toBe(403)
})
