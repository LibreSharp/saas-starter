import { describe, expect, it } from 'vitest'
import en from './en.json'

// The code's source text, to look for the keys it uses.
const sources = import.meta.glob(['../**/*.{ts,tsx}', '!../**/*.test.{ts,tsx}'], { query: '?raw', import: 'default', eager: true }) as Record<string, string>

function has(key: string): boolean {
  let node: unknown = en
  for (const part of key.split('.')) {
    if (typeof node !== 'object' || node === null) return false
    const record = node as Record<string, unknown>
    // A key with plural forms is stored as key_one, key_other ...
    node = part in record ? record[part] : (record[`${part}_other`] ?? undefined)
    if (node === undefined) return false
  }
  return typeof node === 'string'
}

// Keys are not checked by the compiler, so this finds a key used in the code (t('a.b'),
// i18nKey="a.b") that en.json lacks: a typo would show the key itself to people.
describe('en.json', () => {
  it('has every key the code uses', () => {
    const missing: string[] = []
    for (const [file, text] of Object.entries(sources)) {
      for (const match of text.matchAll(/\bt\(\s*'([\w.]+)'|i18nKey="([\w.]+)"/g)) {
        const key = match[1] ?? match[2]
        if (!has(key)) missing.push(`${file}: ${key}`)
      }
    }
    expect(Object.keys(sources).length).toBeGreaterThan(50)
    expect(missing).toEqual([])
  })
})
