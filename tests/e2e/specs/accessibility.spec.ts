import AxeBuilder from '@axe-core/playwright'
import { expect, test, type APIRequestContext, type Page } from '@playwright/test'
import { logInAsAdmin, logOut, signUp } from './helpers'

// WCAG 2.2 AA on every page, in light and dark: axe checks what can be checked automatically
// (contrast, names and labels, roles, landmarks, headings, ...). Keyboard use is checked by the
// tests below. axe can't judge everything (whether a label makes sense, for example), so also try
// new pages with the keyboard and a screen reader.
const wcag = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22a', 'wcag22aa']

// Which options the app has, from its API, so one spec covers every combination.
async function options(request: APIRequestContext) {
  const accounts = (await request.get('/api/auth/me')).status() !== 404
  const organisations = (await request.get('/api/organisations')).status() !== 404
  return { accounts, organisations }
}

// A Todo with a file, so the Todos page is checked with something on it.
async function addTodoWithAFile(page: Page) {
  await page.goto('/todos')
  const title = `Check the contrast ${Date.now()}`
  await page.getByPlaceholder('What needs doing?').fill(title)
  await page.getByRole('button', { name: 'Add' }).click()
  const todo = page.getByRole('listitem').filter({ hasText: title })
  await todo.locator('input[type="file"]').setInputFiles({ name: 'notes.txt', mimeType: 'text/plain', buffer: Buffer.from('notes') })
  await expect(todo.getByRole('button', { name: 'notes.txt', exact: true })).toBeVisible()
}

async function expectAccessible(page: Page, path: string) {
  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme })
    await page.goto(path)
    // The page has rendered: its main heading, or the not-found page's.
    await expect(page.locator('h1').first()).toBeVisible()
    const { violations } = await new AxeBuilder({ page }).withTags(wcag).analyze()
    // Soft, so one run lists every page's problems.
    expect.soft(
      violations.map((v) => `${v.id} (${v.impact}): ${v.help}\n  ${v.nodes.map((n) => n.target.join(' ')).join('\n  ')}`),
      `${path} in ${colorScheme}`,
    ).toEqual([])
  }
}

test('public pages are accessible', async ({ page, request }) => {
  const { accounts, organisations } = await options(request)
  const pages = ['/', '/no-such-page']
  if (accounts) pages.push('/login', '/register', '/forgot-password')
  else {
    await addTodoWithAFile(page)
    pages.push('/todos')
  }
  if (organisations) pages.push('/pricing')

  for (const path of pages) await expectAccessible(page, path)
})

test('signed-in pages are accessible', async ({ page, request }) => {
  const { accounts, organisations } = await options(request)
  test.skip(!accounts, 'No accounts in this app')

  await signUp(page)
  await addTodoWithAFile(page)
  const pages = ['/todos', '/settings', '/settings/security', '/settings/preferences']
  if (organisations)
    pages.push('/organisation', '/organisation/members', '/organisation/billing', '/organisation/integrations', '/organisation/new')
  for (const path of pages) await expectAccessible(page, path)
})

test('the back office is accessible', async ({ page, request }) => {
  const { accounts, organisations } = await options(request)
  test.skip(!accounts, 'No accounts in this app')

  await logInAsAdmin(page)
  const pages = organisations
    ? ['/admin', '/admin/organisations', '/admin/users', '/admin/features', '/admin/audit', '/admin/failed-messages']
    : ['/admin', '/admin/audit', '/admin/failed-messages']
  for (const path of pages) await expectAccessible(page, path)
})

test('the skip link moves focus past the header, and everything shows where focus is', async ({ page, request }) => {
  const { accounts } = await options(request)
  if (accounts) await signUp(page)

  // The first Tab reaches the skip link, which moves focus past the header to the page.
  await page.goto('/todos')
  await expect(page.getByRole('heading', { name: 'Todos' })).toBeVisible()
  await page.keyboard.press('Tab')
  const skip = page.getByRole('link', { name: 'Skip to content' })
  await expect(skip).toBeFocused()
  await page.keyboard.press('Enter')
  await expect(page.locator('main')).toBeFocused()

  // Everything Tab reaches, from the top of the page to the bottom, shows where focus is.
  await page.goto('/todos')
  await expect(page.getByRole('heading', { name: 'Todos' })).toBeVisible()
  for (let i = 0; i < 40; i++) {
    await page.keyboard.press('Tab')
    const focused = await page.evaluate(() => {
      const element = document.activeElement as HTMLElement | null
      if (!element || element === document.body) return null
      const style = getComputedStyle(element)
      const shown = (style.outlineStyle !== 'none' && style.outlineWidth !== '0px') || style.boxShadow !== 'none'
      return { shown, element: element.outerHTML.slice(0, 120) }
    })
    // Past the last thing on the page.
    if (!focused) break
    expect.soft(focused.shown, `a visible focus indicator on ${focused.element}`).toBe(true)
  }
})

test('the account menu works with the keyboard', async ({ page, request }) => {
  const { accounts } = await options(request)
  test.skip(!accounts, 'No accounts in this app')
  await signUp(page)

  // The account menu opens with Enter, is moved through with the keys, and closes with Escape,
  // returning focus to its button.
  const menuButton = page.getByRole('banner').locator('[data-menu="account"]')
  await menuButton.focus()
  await page.keyboard.press('Enter')
  const menu = page.getByRole('menu')
  await expect(menu).toBeVisible()
  // The keys move focus between the items: End to the last, Home and the arrows back.
  const items = menu.getByRole('menuitem')
  await page.keyboard.press('End')
  await expect(items.last()).toBeFocused()
  await page.keyboard.press('Home')
  await expect(items.first()).toBeFocused()
  await page.keyboard.press('ArrowDown')
  await expect(items.nth(1)).toBeFocused()
  await page.keyboard.press('Escape')
  await expect(menu).toBeHidden()
  await expect(menuButton).toBeFocused()

  await logOut(page)
})
