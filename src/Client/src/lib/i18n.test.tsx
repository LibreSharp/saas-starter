import { render, screen, act } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { useTranslation } from 'react-i18next'
import i18n, { chooseLanguage, detectLanguage } from './i18n'
import { formatDate } from './format'

function Greeting() {
  const { t } = useTranslation()
  return <p>{t('common.goHome')}</p>
}

describe('i18n', () => {
  afterEach(async () => {
    localStorage.clear()
    i18n.removeResourceBundle('xx', 'translation')
    await i18n.changeLanguage('en')
  })

  it('shows English, and falls back to it for a key a language lacks', async () => {
    i18n.addResourceBundle('xx', 'translation', { common: { goHome: 'Hem' } })
    render(<Greeting />)
    expect(screen.getByText('Go to the home page')).toBeInTheDocument()
    await act(() => i18n.changeLanguage('xx'))
    expect(screen.getByText('Hem')).toBeInTheDocument()
    expect(i18n.t('time.justNow')).toBe('just now')
  })

  it('detects a supported language and otherwise uses English', () => {
    expect(detectLanguage()).toBe('en')
    localStorage.setItem('language', 'zz')
    expect(detectLanguage()).toBe('en')
  })

  it('sets <html lang> and keeps the choice', async () => {
    await chooseLanguage('en')
    expect(document.documentElement.lang).toBe('en')
    expect(localStorage.getItem('language')).toBe('en')
  })

  it('formats dates in the chosen language', () => {
    expect(formatDate('2026-12-07T12:00:00Z')).toBe(new Date('2026-12-07T12:00:00Z').toLocaleDateString('en'))
  })
})
