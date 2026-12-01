import { expect, test } from '@playwright/test'
import { attachDownloadAndRemoveAFile, emailSubjects, linkFromEmail, logIn, logOut, newEmail, openFromNav, password, register, signUp } from './helpers'

// Accounts: registration with the real confirmation email, sessions, settings and lockout.

test('a new account must confirm its email before logging in', async ({ page }) => {
  const email = newEmail()
  await register(page, email)

  await logIn(page, email)
  await expect(page.getByRole('alert')).toContainText('Confirm your email address first')

  await page.goto(await linkFromEmail(email, '/confirm-email'))
  await expect(page.getByText('Your email address is confirmed.')).toBeVisible()
  await logIn(page, email)
  await expect(page.getByRole('heading', { name: 'Todos' })).toBeVisible()
})

test('reloading and new tabs stay signed in, and logging out in one tab signs out the others', async ({ browser }) => {
  const context = await browser.newContext()
  const first = await context.newPage()
  await signUp(first)

  await first.reload()
  await expect(first.getByRole('heading', { name: 'Todos' })).toBeVisible()

  const second = await context.newPage()
  await second.goto('/settings')
  await expect(second.getByRole('heading', { name: 'Settings' })).toBeVisible()

  // Page scripts can't read the refresh token: it's in an HttpOnly, Secure cookie, whose
  // __Secure- prefix means only HTTPS pages (and localhost) can set it.
  const cookie = (await context.cookies()).find((c) => c.name === '__Secure-refresh_token')
  expect(cookie?.httpOnly).toBe(true)
  expect(cookie?.secure).toBe(true)
  expect(cookie?.sameSite).toBe('Strict')
  expect(await first.evaluate(() => document.cookie)).not.toContain('refresh_token')

  // The other tab leaves its signed-in page at once, not on its next request.
  await logOut(first)
  await expect(second).toHaveURL(/\/login/)
  await context.close()
})

test("a user's todos update live in their other tabs, and other users don't see them", async ({ browser }) => {
  const mine = await browser.newContext()
  const first = await mine.newPage()
  await signUp(first)
  // A new tab is signed in already: it shares the refresh cookie.
  const second = await mine.newPage()
  await second.goto('/todos')
  await expect(second.getByRole('heading', { name: 'Todos' })).toBeVisible()

  const title = `Private todo ${Date.now()}`
  await first.getByPlaceholder('What needs doing?').fill(title)
  await first.getByRole('button', { name: 'Add' }).click()
  await expect(second.getByText(title)).toBeVisible()

  const someoneElse = await (await browser.newContext()).newPage()
  await signUp(someoneElse)
  await expect(someoneElse.getByText('Loading…')).toBeHidden()
  await expect(someoneElse.getByText(title)).toHaveCount(0)
})

test('signed-out visitors are sent to log in, then back where they were going', async ({ page }) => {
  const email = await signUp(page)
  await logOut(page)

  await page.goto('/settings')
  await expect(page).toHaveURL(/\/login$/)
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByLabel('Password', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Log in', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Settings' })).toBeVisible()
})

test('the display name changed in Settings shows in the user menu', async ({ page }) => {
  await signUp(page)
  await openFromNav(page, 'Settings')
  await page.getByLabel('Display name (optional)').fill('Ada Lovelace')
  await page.getByRole('button', { name: 'Save profile' }).click()

  await expect(page.getByText('Profile saved.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Ada Lovelace' })).toBeVisible()
})

test('a sign-in from another browser is emailed, but not one from the browser that signed up', async ({ page, browser }) => {
  const email = await signUp(page)
  await logOut(page)
  await logIn(page, email)
  await expect(page.getByRole('heading', { name: 'Todos' })).toBeVisible()

  const elsewhere = await browser.newPage()
  await logIn(elsewhere, email)
  await expect(elsewhere.getByRole('heading', { name: 'Todos' })).toBeVisible()

  const newSignIns = async () => (await emailSubjects(email)).filter((subject) => subject === 'A new sign-in to your account').length
  await expect.poll(newSignIns, { timeout: 20_000 }).toBe(1)
  await elsewhere.close()
})

test('changing the email asks for the password', async ({ page }) => {
  await signUp(page)
  await openFromNav(page, 'Settings')
  const profile = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Profile' }) })

  const newAddress = newEmail('changed')
  await profile.getByLabel('Email (you log in with this)').fill(newAddress)
  await profile.getByLabel("Your password, to confirm it's you").fill('wrong-password')
  await profile.getByRole('button', { name: 'Save profile' }).click()
  await expect(profile.getByText('The password is incorrect.')).toBeVisible()

  await profile.getByLabel("Your password, to confirm it's you").fill(password)
  await profile.getByRole('button', { name: 'Save profile' }).click()
  await expect(profile.getByText(`open the link we've sent to ${newAddress}`)).toBeVisible()
})

test('an uploaded profile picture is cropped, resized and shown in the user menu', async ({ page }) => {
  await signUp(page)
  await openFromNav(page, 'Settings')

  // A 3 × 2 PNG: the browser crops the middle square and scales it to 256 × 256 before uploading.
  const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAMAAAACCAYAAACddGYaAAAAE0lEQVR4nGM8EaDxnwEKmBiQAAA02AJDvTYreAAAAABJRU5ErkJggg==', 'base64')
  await page.getByLabel('Choose a picture').setInputFiles({ name: 'me.png', mimeType: 'image/png', buffer: png })

  await expect(page.getByRole('button', { name: 'Change picture' })).toBeVisible()
  const picture = page.getByRole('banner').locator('img[src^="/media/users/"]')
  await expect(picture).toBeVisible()
  await expect.poll(() => picture.evaluate((img: HTMLImageElement) => [img.naturalWidth, img.naturalHeight])).toEqual([256, 256])

  await page.getByRole('button', { name: 'Remove' }).click()
  await expect(page.getByRole('button', { name: 'Upload picture' })).toBeVisible()
  await expect(page.getByRole('banner').locator('img[src^="/media/"]')).toHaveCount(0)
})

test('a file is attached to a todo, downloaded and removed', async ({ page }) => {
  await signUp(page)
  await attachDownloadAndRemoveAFile(page)
})

test('a forgotten password is reset from the emailed link', async ({ page }) => {
  const email = await signUp(page)
  await logOut(page)

  await page.goto('/forgot-password')
  await page.getByLabel('Email', { exact: true }).fill(email)
  await page.getByRole('button', { name: 'Send reset link' }).click()
  await expect(page.getByRole('status')).toContainText(email)

  await page.goto(await linkFromEmail(email, '/reset-password'))
  await page.getByLabel('New password', { exact: true }).fill('N3w-P@ssword!')
  await page.getByLabel('Confirm new password', { exact: true }).fill('N3w-P@ssword!')
  await page.getByRole('button', { name: 'Set new password' }).click()
  await expect(page.getByText('Your password has been reset.')).toBeVisible()

  await logIn(page, email, 'N3w-P@ssword!')
  await expect(page.getByRole('heading', { name: 'Todos' })).toBeVisible()
})

test('repeated wrong passwords lock the account', async ({ page }) => {
  const email = await signUp(page)
  await logOut(page)

  for (let attempt = 0; attempt < 5; attempt++) {
    await logIn(page, email, 'not-the-password')
    await expect(page.getByRole('alert')).toBeVisible()
  }

  await logIn(page, email)
  await expect(page.getByRole('alert')).toContainText('locked')
  await expect(page.getByRole('link', { name: 'Reset your password' })).toBeVisible()
})
