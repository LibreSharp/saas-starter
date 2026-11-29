import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { Layout } from '../components/Layout'
import { renderRoutes } from '../test/render'
import { resetThemeForTests, themeScript } from './theme'

function renderSite() {
  return renderRoutes([{ path: '/', element: <Layout />, children: [{ index: true, element: <p>Home</p> }] }])
}

describe('Theme', () => {
  afterEach(() => resetThemeForTests())

  it("follows the device's setting until someone picks one", async () => {
    renderSite()

    expect(await screen.findByRole('combobox', { name: 'Theme' })).toHaveValue('system')
    expect(document.documentElement).not.toHaveClass('light')
    expect(document.documentElement).not.toHaveClass('dark')
  })

  it('applies and remembers the choice', async () => {
    renderSite()

    await userEvent.selectOptions(await screen.findByRole('combobox', { name: 'Theme' }), 'dark')
    expect(document.documentElement).toHaveClass('dark')
    expect(localStorage.getItem('theme')).toBe('dark')

    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Theme' }), 'system')
    expect(document.documentElement).not.toHaveClass('dark')
    expect(localStorage.getItem('theme')).toBeNull()
  })

  it('the inline script sets the remembered theme before the app loads', () => {
    localStorage.setItem('theme', 'light')

    new Function(themeScript)()

    expect(document.documentElement).toHaveClass('light')
  })

  it('the inline script ignores anything else in storage', () => {
    localStorage.setItem('theme', 'x" onload="alert(1)')

    new Function(themeScript)()

    expect(document.documentElement.className).toBe('')
  })
})
