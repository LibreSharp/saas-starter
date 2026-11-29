import { useSyncExternalStore } from 'react'

// Which optional cookies the visitor accepts. Necessary cookies (signing in, this choice itself)
// need no consent, so aren't here.
export type ConsentChoice = { analytics: boolean; marketing: boolean }

// The choice lives in a first-party cookie, so it lasts across visits without an account:
// "<policy version>.<analytics 0|1>.<marketing 0|1>", such as "1.1.0". A choice made under an older
// policy version (Analytics:ConsentVersion) doesn't count, so the banner asks again.
export const consentCookie = 'cookie_consent'

// About six months, after which people are asked again, as European regulators expect.
const maxAgeSeconds = 182 * 24 * 60 * 60

function readCookie(): string | null {
  if (typeof document === 'undefined') return null
  const entry = document.cookie.split('; ').find((c) => c.startsWith(`${consentCookie}=`))
  return entry ? decodeURIComponent(entry.slice(consentCookie.length + 1)) : null
}

export function parseConsent(value: string | null, version: number): ConsentChoice | null {
  const match = value?.match(/^(\d+)\.([01])\.([01])$/)
  if (!match || Number(match[1]) !== version) return null
  return { analytics: match[2] === '1', marketing: match[3] === '1' }
}

type State = { cookie: string | null; editing: boolean }

let state: State | null = null
const listeners = new Set<() => void>()
const choiceListeners = new Set<(version: number, choice: ConsentChoice) => void>()

function current(): State {
  return (state ??= { cookie: readCookie(), editing: false })
}

function update(next: Partial<State>) {
  state = { ...current(), ...next }
  listeners.forEach((listener) => listener())
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

const prerendering: State = { cookie: null, editing: false }

// The visitor's choice under the current policy version (null: not made yet), and whether they've
// asked to change it ("Cookie settings").
export function useConsent(version: number | undefined) {
  const { cookie, editing } = useSyncExternalStore(subscribe, current, () => prerendering)
  return { choice: version === undefined ? null : parseConsent(cookie, version), editing }
}

export function readConsent(version: number): ConsentChoice | null {
  return parseConsent(current().cookie, version)
}

function store(version: number, choice: ConsentChoice) {
  const value = `${version}.${choice.analytics ? 1 : 0}.${choice.marketing ? 1 : 0}`
  const secure = window.location.protocol === 'https:' ? '; Secure' : ''
  document.cookie = `${consentCookie}=${value}; Max-Age=${maxAgeSeconds}; Path=/; SameSite=Lax${secure}`
  update({ cookie: value, editing: false })
}

// The visitor chose, in the banner: kept in the cookie, and passed on to whoever listens (with an
// account, AccountConsentSync saves it there too).
export function chooseConsent(version: number, choice: ConsentChoice) {
  store(version, choice)
  choiceListeners.forEach((listener) => listener(version, choice))
}

// A choice saved with the visitor's account, applied to this browser.
export function applySavedConsent(version: number, choice: ConsentChoice) {
  if (current().cookie !== `${version}.${choice.analytics ? 1 : 0}.${choice.marketing ? 1 : 0}`) store(version, choice)
}

export function onConsentChosen(listener: (version: number, choice: ConsentChoice) => void) {
  choiceListeners.add(listener)
  return () => {
    choiceListeners.delete(listener)
  }
}

// "Cookie settings" in the footer: shows the banner's choices again.
export function openConsentSettings() {
  update({ editing: true })
}

export function closeConsentSettings() {
  update({ editing: false })
}

// For tests: forget the choice, as a new browser would.
export function resetConsentForTests() {
  document.cookie = `${consentCookie}=; Max-Age=0; Path=/`
  state = null
  choiceListeners.clear()
}
