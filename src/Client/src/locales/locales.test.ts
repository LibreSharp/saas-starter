import { describe, expect, it } from 'vitest'
import en from './en.json'
import th from './th.json'
import zh from './zh.json'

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

type Tree = { [key: string]: string | Tree }

function flatten(tree: Tree, prefix = ''): Record<string, string> {
  const out: Record<string, string> = {}
  for (const [key, value] of Object.entries(tree)) {
    if (typeof value === 'string') out[prefix + key] = value
    else Object.assign(out, flatten(value, `${prefix}${key}.`))
  }
  return out
}

// What a translation must keep: {{placeholders}} and <tags>.
const tokens = (text: string) => (text.match(/\{\{\w+\}\}|<\/?\w+\s*\/?>/g) ?? []).sort()

// Languages without a "one" plural form (Thai, Chinese) only have key_other.
const withoutOne = (keys: string[]) => keys.filter((key) => !key.endsWith('_one')).sort()

describe.each([
  ['th', th],
  ['zh', zh],
])('%s.json', (_code, translation) => {
  const english = flatten(en as Tree)
  const translated = flatten(translation as Tree)

  it('has the same keys as en.json', () => {
    expect(Object.keys(translated).sort()).toEqual(withoutOne(Object.keys(english)))
  })

  it('keeps every placeholder and tag', () => {
    const different = Object.keys(translated).filter((key) => tokens(translated[key]) .join() !== tokens(english[key]).join())
    expect(different).toEqual([])
  })
})
