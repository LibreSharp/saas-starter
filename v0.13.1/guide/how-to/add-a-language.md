---
url: /saas-starter/v0.13.1/guide/how-to/add-a-language.md
---
# Add a language

::: tip What this page covers
Every choice of `--Persistence`, `--Auth`, `--IncludeTests` and `--Aspire`: a label says
which options a part is for. The copy in your app's `docs/` folder has only the parts for yours.
`ApiHost` stands for your app's name.
:::

The interface's text lives in resource files, one per language, in
`src/Client/src/locales/`. English (`en.json`) is the source and the fallback: a text missing
from another language shows in English, so a language can be added a page at a time.

Thai (`th`) and Simplified Chinese (`zh`) come with the template, as a start: have a native
speaker read them before you rely on them. They are good examples to copy from, and a language
you don't need can be removed from `lib/i18n.ts` and `Localization:Languages`.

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

## The server's texts

What the server writes, in the person's language: the messages the API returns (validation
errors, refusals), and what it writes in their name (emails, security notices and notifications).

1. Add the language to `Localization:Languages` in `appsettings.json`, English first or not: the
   first one is the default. The client's language switch and the server's list should match.
2. Add `src/ApiHost/Locales/<language>.json` (for example `th.json`), an object of the English
   text and its translation. Keep the `{0}`, `{1}` placeholders:

   ```json
   {
     "Confirm your email address": "ยืนยันที่อยู่อีเมลของคุณ",
     "{0} has invited you to create an account. To choose your password, open:": "{0} ได้เชิญคุณ…"
   }
   ```

   The English text is the key, so the code reads as it does and English needs no file. A text
   with no entry is shown in English, so a language can be added a little at a time. Search the
   source for `Texts.T(` to find them all.

How the language is chosen:

* **A request** is in the language the client asks for in its `Accept-Language` header, which it
  sends from the language its person chose, when it's one of `Localization:Languages`.
* **Emails, security notices and notifications** are written in the recipient's saved language
  (Settings → Preferences, or the one in their browser when they first sign in), not in the
  language of whoever caused them. People with no saved language get the default.
* **Their time zone** is saved from the browser the first time they sign in, and can be changed in
  Settings → Preferences. Use `preferences.TimeZoneFor()` for anything that depends on their day:
  daily limits, reminders, the times in emails. It needs the operating system's time zone data
  (`tzdata`, in the standard .NET images).

In your own code, write a text as `Texts.T("English text")`, or with arguments
`Texts.T("{0} joined {1}", name, organisation)`, so a translation can reorder them. In a message
handler that writes for someone, set their language first:

```csharp
using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, userId, cancellationToken));
```

A notification's `Title` and `Body` are English texts too: `new SendNotification(userId, category,
"{0} joined {1}", Arguments: [name, organisation])`, and the handler writes them in the
recipient's language.

## What isn't translated

* **The public pages are pre-rendered in English.** The app switches to the chosen language once
  it has loaded in the browser, so a search engine sees English.
* **The terms and privacy policy** are starting points for you to replace, with a lawyer's help
  in each language you offer.
* **The back office and the Integrations page** are for the people running the app and for
  developers, so they stay in English.
* **Plan names and descriptions** come from the plan catalogue in code and the client's resource
  files; add the plan's text to the client's `en.json` and your language.
* **Messages from Identity's own validators** (such as password rules) are translated only where
  `Locales/<language>.json` has their English text.

## Check the layout in a long language

German and Finnish are often 30 to 40 percent longer than English. `npm run pseudo` (in
`src/Client`) writes `src/locales/pseudo.json`: every text of `en.json` made longer, with accents,
so truncated or wrapped text stands out. Add it to `resources` in `lib/i18n.ts`, choose it in the
language switch, and look through the pages. Remove it before you ship.
