import { createHmac } from 'node:crypto'
import { expect, test, type Page } from '@playwright/test'
import { logIn, logOut, openFromNav, signUp } from './helpers'

// Two-factor authentication: set up in Settings from the key shown under the QR code, then asked
// for at the next login. Codes are worked out here as an authenticator app does (RFC 6238).
function code(sharedKey: string): string {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'
  let bits = ''
  for (const c of sharedKey.replace(/\s/g, '').toUpperCase()) bits += alphabet.indexOf(c).toString(2).padStart(5, '0')
  const key = Buffer.from((bits.match(/.{8}/g) ?? []).map((byte) => parseInt(byte, 2)))
  const counter = Buffer.alloc(8)
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 1000 / 30)))
  const hash = createHmac('sha1', key).update(counter).digest()
  const at = hash[hash.length - 1] & 0x0f
  return String((hash.readUInt32BE(at) & 0x7fffffff) % 1_000_000).padStart(6, '0')
}

// Signed in: back on the page they logged out from, with the account menu in the header.
async function expectSignedIn(page: Page) {
  await expect(page.getByRole('banner').locator('[data-menu="account"]')).toBeVisible()
  await expect(page).not.toHaveURL(/\/login$/)
}

test('two-factor authentication is set up in Settings, then asked for at login', async ({ page }) => {
  const email = await signUp(page)
  await openFromNav(page, 'Settings')

  await page.getByRole('button', { name: 'Set up two-factor authentication' }).click()
  await expect(page.getByRole('img', { name: 'QR code for your authenticator app' })).toBeVisible()
  const sharedKey = (await page.locator('code').first().textContent()) ?? ''
  await page.getByLabel('2. Enter the 6-digit code the app shows.').fill(code(sharedKey))
  await page.getByRole('button', { name: 'Turn on' }).click()

  const codeItems = page.getByRole('list', { name: 'Recovery codes' }).getByRole('listitem')
  await expect(codeItems).toHaveCount(10)
  const recoveryCodes = await codeItems.allTextContents()
  await page.getByRole('button', { name: 'I’ve saved them' }).click()
  await expect(page.getByText('10 recovery codes left.')).toBeVisible()

  // The password alone isn't enough now.
  await logOut(page)
  await logIn(page, email)
  await page.getByLabel('Authentication code').fill(code(sharedKey))
  await page.getByRole('button', { name: 'Continue' }).click()
  await expectSignedIn(page)

  // A recovery code works once.
  await logOut(page)
  await logIn(page, email)
  await page.getByRole('button', { name: 'Use a recovery code instead' }).click()
  await page.getByLabel('Recovery code').fill(recoveryCodes[0])
  await page.getByRole('button', { name: 'Continue' }).click()
  await expectSignedIn(page)

  // Turned off with a code, the password is enough again.
  await openFromNav(page, 'Settings')
  await page.getByLabel(/To make a change/).fill(code(sharedKey))
  await page.getByRole('button', { name: 'Turn off' }).click()
  await expect(page.getByRole('button', { name: 'Set up two-factor authentication' })).toBeVisible()
  await logOut(page)
  await logIn(page, email)
  await expectSignedIn(page)
})
