import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import en from '../locales/en.json'
import th from '../locales/th.json'
import zh from '../locales/zh.json'

// Translations with i18next (react-i18next in components: useTranslation). Every piece of text
// the interface shows is a key in a resource file, src/locales/<language>.json; English is the
// source and the fallback, so a key missing from another language shows in English.
//
// To add a language: copy en.json to <code>.json (for example th.json), translate it, and add
// it to `resources` and `languageNames` below. The language switch appears once there are two.
// Thai (th) and Simplified Chinese (zh) come with the template, as a start: have a native speaker
// review them before you rely on them.
export const resources = {
  en: { translation: en },
  th: { translation: th },
  zh: { translation: zh },
}

// What each language calls itself, in the switch.
export const languageNames: Record<string, string> = {
  en: 'English',
  th: 'ไทย',
  zh: '简体中文',
}

export const languages = Object.keys(resources)

const storageKey = 'language'

// The language to start in: the person's choice kept in this browser, else the browser's
// languages in order of preference ("th-TH" matches "th"), else English.
export function detectLanguage(): string {
  try {
    const stored = localStorage.getItem(storageKey)
    if (stored && languages.includes(stored)) return stored
  } catch {
    // Private browsing can refuse storage.
  }
  for (const tag of navigator.languages ?? [navigator.language]) {
    const match = languages.find((language) => tag.toLowerCase().split('-')[0] === language)
    if (match) return match
  }
  return 'en'
}

// Pre-rendered pages are English, so the app starts in English and switches after it has loaded
// in the browser (a first render in another language would not match the pre-rendered HTML).
void i18n.use(initReactI18next).init({
  resources,
  lng: 'en',
  fallbackLng: 'en',
  interpolation: { escapeValue: false }, // React escapes already.
})

// Sets the language of the interface and of <html lang>, and keeps the choice in this browser.
// Without a language, uses the one detected from the browser; that is not stored.
export async function chooseLanguage(language?: string) {
  const chosen = language && languages.includes(language) ? language : detectLanguage()
  if (language) {
    try {
      localStorage.setItem(storageKey, chosen)
    } catch {
      // The choice still applies to this page.
    }
  }
  await i18n.changeLanguage(chosen)
  if (language) chosenListeners.forEach((listener) => listener(chosen))
}

const chosenListeners = new Set<(language: string) => void>()

// Calls the listener whenever the person picks a language (not when one is applied from their
// saved preferences), so it can be saved to their account (features/account/PreferencesSync.tsx).
export function onLanguageChosen(listener: (language: string) => void): () => void {
  chosenListeners.add(listener)
  return () => chosenListeners.delete(listener)
}

// The language kept in this browser by an earlier choice, if any.
export function storedLanguage(): string | null {
  try {
    const stored = localStorage.getItem(storageKey)
    return stored && languages.includes(stored) ? stored : null
  } catch {
    return null
  }
}

// Applies the language saved in their account when they sign in, without saving it again.
export async function applySavedLanguage(language: string) {
  if (!languages.includes(language)) return
  try {
    localStorage.setItem(storageKey, language)
  } catch {
    // The choice still applies to this page.
  }
  await i18n.changeLanguage(language)
}

i18n.on('languageChanged', (language) => {
  if (typeof document !== 'undefined') document.documentElement.lang = language
})

// The language's tag for Intl (dates, numbers, relative times).
export function currentLocale(): string {
  return i18n.language || 'en'
}

export default i18n
