import { expect, type Page } from '@playwright/test'

const mailpit = process.env.MAILPIT_URL ?? 'http://localhost:8025'

export const password = 'P@ssword123!'

// A new, unique email address for each test, so tests never share an account.
export function newEmail(prefix = 'user'): string {
  return `${prefix}-${Date.now()}-${Math.floor(Math.random() * 1e6)}@example.com`
}

// Waits for an email to this address in Mailpit (which the app sends to over SMTP) and returns
// the first link in it to the given page, such as "/confirm-email".
export async function linkFromEmail(to: string, page: string): Promise<string> {
  let link: string | undefined
  await expect
    .poll(
      async () => {
        const search = await fetch(`${mailpit}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`)
        const { messages } = (await search.json()) as { messages: { ID: string }[] }
        for (const { ID } of messages) {
          const message = (await (await fetch(`${mailpit}/api/v1/message/${ID}`)).json()) as { Text: string }
          link = message.Text.match(/https?:\/\/\S+/g)?.find((url) => new URL(url).pathname === page)
          if (link) return true
        }
        return false
      },
      { message: `an email to ${to} with a ${page} link`, timeout: 20_000 },
    )
    .toBe(true)
  return link!
}

// The subjects of every email sent to this address so far, from Mailpit.
export async function emailSubjects(to: string): Promise<string[]> {
  const search = await fetch(`${mailpit}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`)
  const { messages } = (await search.json()) as { messages: { Subject: string }[] }
  return messages.map((message) => message.Subject)
}

export async function register(page: Page, email: string) {
  await page.goto('/register')
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Password', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByText(`sent a confirmation link to ${email}`)).toBeVisible()
}

export async function confirmEmail(page: Page, email: string) {
  await page.goto(await linkFromEmail(email, '/confirm-email'))
  await expect(page.getByText('Your email address is confirmed.')).toBeVisible()
}

export async function logIn(page: Page, email: string, pass = password) {
  await page.goto('/login')
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Password', { exact: true }).fill(pass)
  await page.getByRole('button', { name: 'Log in', exact: true }).click()
}

// Opens a signed-in page through the sidebar's navigation, as a user would. (page.goto works too:
// a reload signs back in with the refresh cookie, a moment later.)
export async function openFromNav(page: Page, name: 'Todos' | 'Organisation' | 'Settings' | 'Admin') {
  await page.getByRole('banner').getByRole('navigation').getByRole('link', { name, exact: true }).click()
}

// Opens one of a page's tabs (Settings, Organisation and Admin have them), by its name.
export async function openTab(page: Page, tabs: 'Settings' | 'Organisation' | 'Admin', name: string) {
  await page.getByRole('navigation', { name: tabs }).getByRole('link', { name, exact: true }).click()
}

export async function logOut(page: Page) {
  // The user menu: the button with the user's name at the bottom of the sidebar.
  await page.getByRole('banner').locator('[data-menu="account"]').click()
  await page.getByRole('menuitem', { name: 'Log out' }).click()
  await expect(page).toHaveURL(/\/login$/)
}

// Registers, confirms the email from the real email, and logs in, ending on the Todos page.
export async function signUp(page: Page, email = newEmail()): Promise<string> {
  await register(page, email)
  await confirmEmail(page, email)
  await logIn(page, email)
  await expect(page.getByRole('heading', { name: 'Todos' })).toBeVisible()
  return email
}

// The admin: the app must list E2E_ADMIN_EMAIL in Accounts:AdminEmails. Against the Development
// app, use the demo user: E2E_ADMIN_EMAIL=demo@example.com E2E_ADMIN_PASSWORD=Demo123!
export const adminEmail = process.env.E2E_ADMIN_EMAIL ?? 'admin-e2e@example.com'
export const adminPassword = process.env.E2E_ADMIN_PASSWORD ?? password

// Logs in as the admin, signing up first if the account doesn't exist yet (the first test to run).
export async function logInAsAdmin(page: Page) {
  await page.goto('/login')
  await page.getByLabel('Email', { exact: true }).fill(adminEmail)
  await page.getByLabel('Password', { exact: true }).fill(adminPassword)
  await page.getByRole('button', { name: 'Log in', exact: true }).click()
  const loggedIn = await page
    .getByRole('heading', { name: 'Todos' })
    .waitFor({ timeout: 5_000 })
    .then(() => true, () => false)
  if (!loggedIn) {
    await signUp(page, adminEmail)
  }
}

// Adds a Todo on the Todos page, attaches a file to it (uploaded with a signed URL), downloads
// it under its name, and removes it again.
export async function attachDownloadAndRemoveAFile(page: Page) {
  const title = `Send the quote ${Date.now()}`
  await page.getByPlaceholder('What needs doing?').fill(title)
  await page.getByRole('button', { name: 'Add' }).click()
  const todo = page.getByRole('listitem').filter({ hasText: title })
  await expect(todo).toBeVisible()

  const contents = '%PDF-1.7 the quote'
  // The button opens the file input; Playwright fills it directly.
  await expect(todo.getByRole('button', { name: `Attach file to ${title}` })).toBeVisible()
  await todo.locator('input[type="file"]').setInputFiles({ name: 'Quote – March.pdf', mimeType: 'application/pdf', buffer: Buffer.from(contents) })
  const attachment = todo.getByRole('button', { name: 'Quote – March.pdf', exact: true })
  await expect(attachment).toBeVisible()

  const [download] = await Promise.all([page.waitForEvent('download'), attachment.click()])
  expect(download.suggestedFilename()).toBe('Quote – March.pdf')
  const saved = await download.createReadStream()
  const chunks: Buffer[] = []
  for await (const chunk of saved) chunks.push(chunk as Buffer)
  expect(Buffer.concat(chunks).toString()).toBe(contents)

  await todo.getByRole('button', { name: 'Remove Quote – March.pdf' }).click()
  await expect(attachment).toHaveCount(0)
}
