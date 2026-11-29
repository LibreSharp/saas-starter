import { useSyncExternalStore } from 'react'

// Light, dark, or the device's setting ("system", the default). The choice is kept in this
// browser's localStorage and shown by a class on <html> ("light" or "dark"; none for system),
// which index.css's dark variant reads. root.tsx sets that class before the page first paints
// (themeScript), so a pre-rendered page never flashes the wrong colours. With an account, the
// choice is also saved in the user's preferences (features/account/PreferencesSync.tsx).
export type Theme = 'system' | 'light' | 'dark'

export const themes: Theme[] = ['system', 'light', 'dark']

const storageKey = 'theme'

// Runs inline in <head> before anything renders. The production Content-Security-Policy allows it
// by its hash (ClientAppHosting.cs), so keep it a plain constant.
export const themeScript = `try{var t=localStorage.getItem('${storageKey}');if(t==='light'||t==='dark')document.documentElement.classList.add(t)}catch(e){}`

export function isTheme(value: unknown): value is Theme {
  return themes.includes(value as Theme)
}

function readStored(): Theme {
  try {
    const value = localStorage.getItem(storageKey)
    return isTheme(value) ? value : 'system'
  } catch {
    return 'system'
  }
}

let current: Theme | null = null
const listeners = new Set<() => void>()
const changeListeners = new Set<(theme: Theme) => void>()

function get(): Theme {
  return (current ??= readStored())
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

function apply(theme: Theme) {
  current = theme
  try {
    if (theme === 'system') localStorage.removeItem(storageKey)
    else localStorage.setItem(storageKey, theme)
  } catch {
    // Private browsing can refuse storage: the theme still applies to this page.
  }
  const root = document.documentElement
  root.classList.remove('light', 'dark')
  if (theme !== 'system') root.classList.add(theme)
  listeners.forEach((listener) => listener())
}

export function useTheme(): Theme {
  return useSyncExternalStore(subscribe, get, () => 'system')
}

// The person chose a theme: applied, and passed on to whoever listens (with an account,
// PreferencesSync saves it there too).
export function chooseTheme(theme: Theme) {
  apply(theme)
  changeListeners.forEach((listener) => listener(theme))
}

// A theme saved in the user's preferences, applied to this browser.
export function applySavedTheme(theme: Theme) {
  if (get() !== theme) apply(theme)
}

export function readTheme(): Theme {
  return get()
}

export function onThemeChosen(listener: (theme: Theme) => void) {
  changeListeners.add(listener)
  return () => {
    changeListeners.delete(listener)
  }
}

// For tests: as a new browser would start.
export function resetThemeForTests() {
  current = null
  changeListeners.clear()
  try {
    localStorage.removeItem(storageKey)
  } catch {
    // Nothing stored.
  }
  document.documentElement.classList.remove('light', 'dark')
}
