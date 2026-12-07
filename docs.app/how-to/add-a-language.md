# Add a language

The interface's text lives in resource files, one per language, in
`src/Client/src/locales/`. English (`en.json`) is the source and the fallback: a text missing
from another language shows in English, so a language can be added a page at a time.

## Add one

1. Copy `en.json` to the language's code, for example `th.json`, and translate the values. Keep
   the keys, and the `{{name}}` placeholders and `<tags>` inside the values: `"{{count}} days left"`,
   `"go to <settings>Settings</settings>"`.
2. Register it in `src/Client/src/lib/i18n.ts`:

   ```ts
   import th from '../locales/th.json'

   export const resources = {
     en: { translation: en },
     th: { translation: th },
   }

   export const languageNames: Record<string, string> = {
     en: 'English',
     th: 'ไทย',
   }
   ```

That's all. A language switch appears in the footer and in Settings → Preferences once there are
two languages. The app starts in the language the person chose, else the first of their browser's
languages it has, else English. The choice is kept in the browser, and sets `<html lang>`.

Words that change with a number (`"{{count}} day left"` and `"{{count}} days left"`) are written
as `key_one` and `key_other`; other languages add the forms they need (`key_zero`, `key_few` ...).
[i18next's plural rules](https://www.i18next.com/translation-function/plurals) say which.

## Write your own pages in it

Use `useTranslation` and a key in `en.json`, never text in the component:

```tsx
const { t } = useTranslation()
return <h1>{t('projects.title')}</h1>
```

A test (`locales/locales.test.ts`) fails when the code uses a key `en.json` doesn't have, so a typo
can't reach people. Show dates and numbers with `formatDate`, `formatDateTime` and `formatNumber`
(`lib/format.ts`), which use the chosen language rather than the browser's.

## What isn't translated

- **The public pages are pre-rendered in English.** The app switches to the chosen language once
  it has loaded in the browser, so a search engine sees English.
- **Texts from the server** (validation messages, plan names and descriptions, notification and
  email texts) are in English; translating the server is a separate step.
- **The terms and privacy policy** are starting points for you to replace, with a lawyer's help
  in each language you offer.
- **The back office and the Integrations page** are for the people running the app and for
  developers, so they stay in English.
