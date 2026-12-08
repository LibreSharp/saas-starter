// Writes src/locales/pseudo.json: every text of en.json made about 40% longer, with accents, so
// that text which doesn't fit (cut off, wrapped badly, overlapping) stands out before a real
// translation exists. German and Finnish run that much longer than English.
//
//   npm run pseudo
//
// Then add it to `resources` and `languageNames` in src/lib/i18n.ts, choose it in the language
// switch, and look through the pages. Remove it again before you ship.
import { readFileSync, writeFileSync } from 'node:fs'

const accents = { a: 'á', e: 'é', i: 'í', o: 'ö', u: 'ü', c: 'ç', n: 'ñ', y: 'ý', A: 'Å', E: 'É', I: 'Î', O: 'Ö', U: 'Ü' }
const padding = ' ·ĺöŕéḿ ïƥśüḿ ðöĺöŕ śïţ'

// Keeps {{placeholders}} and <tags> as they are: they're code, not text.
const code = /(\{\{[^}]*\}\}|<\/?[A-Za-z0-9]+\s*\/?>)/

function pseudo(text) {
  const words = text
    .split(code)
    .map((part, index) => (index % 2 === 1 ? part : [...part].map((c) => accents[c] ?? c).join('')))
    .join('')
  const extra = Math.ceil(text.replace(code, '').length * 0.4)
  return `[${words}${padding.repeat(Math.ceil(extra / padding.length)).slice(0, extra)}]`
}

const convert = (value) =>
  typeof value === 'string' ? pseudo(value) : Object.fromEntries(Object.entries(value).map(([key, inner]) => [key, convert(inner)]))

const source = JSON.parse(readFileSync(new URL('../src/locales/en.json', import.meta.url), 'utf8'))
writeFileSync(new URL('../src/locales/pseudo.json', import.meta.url), `${JSON.stringify(convert(source), null, 2)}\n`)
console.log('Wrote src/locales/pseudo.json')
