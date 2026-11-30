import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync, readdirSync } from 'node:fs'
import { transform } from './conditionals.mjs'

const md = (...lines) => lines.join('\n')

test('list items get a badge naming their options', () => {
  const out = transform(md('- Always', '<!--#if (Identity) -->', '- Accounts', '  more', '<!--#endif -->', '- Also always'))
  assert.equal(out, md('- Always', '- <Badge type="info" text="With accounts" /> Accounts more', '- Also always'))
})

test('table rows get a badge in their first cell', () => {
  const out = transform(md('| a | b |', '|---|---|', '<!--#if (IsEfCore) -->', '| x | y |', '<!--#endif -->'))
  assert.match(out, /^\| <Badge type="info" text="EF Core" \/> x \| y \|$/m)
})

test('a block of its own goes in a titled box, with the else branch named too', () => {
  const out = transform(md('Intro.', '', '<!--#if (Saas) -->', '## Organisations', 'Text.', '<!--#else -->', 'Other.', '<!--#endif -->'))
  assert.match(out, /::: info With organisations\n## Organisations\nText.\n:::/)
  assert.match(out, /::: info Without organisations\nOther.\n:::/)
})

test('a condition inside a paragraph shows the whole paragraph for each case', () => {
  const out = transform(md('', 'Deleting publishes a message; each feature', '<!--#if (Saas) -->', 'leaves organisations.', '<!--#else -->', 'deletes data.', '<!--#endif -->', ''))
  assert.match(out, /::: info With organisations\nDeleting publishes a message; each feature\nleaves organisations.\n:::/)
  assert.match(out, /::: info Without organisations\nDeleting publishes a message; each feature\ndeletes data.\n:::/)
})

test('a box straight before a code block keeps the code block whole', () => {
  const out = transform(md('', '<!--#if (Saas) -->', 'Organisations.', '<!--#endif -->', '<!-- file: a.cs -->', '```csharp', '<!--#if (Saas) -->', 'using X;', '<!--#endif -->', 'class A {}', '```'))
  assert.match(out, /::: info With organisations\nOrganisations.\n:::/)
  assert.match(out, /<!-- file: a.cs -->\n\n?::: code-group\n```csharp \[With organisations\]\nusing X;\nclass A \{\}\n```/)
})

test('a condition inside a list item shows that item once for each case, with a badge', () => {
  const out = transform(md('', '- First.', '- Second,', '<!--#if (Identity) -->', '  for each user.', '<!--#endif -->', '- Third.', ''))
  assert.equal(out, md('', '- First.', '- <Badge type="info" text="With accounts" /> Second, for each user.', '- <Badge type="info" text="Without accounts" /> Second,', '- Third.', ''))
})

test('a code block that differs by option becomes a code group, default options first', () => {
  const out = transform(md('```cs', 'class A', '<!--#if (IsMarten) -->', '  Marten', '<!--#else -->', '  EfCore', '<!--#endif -->', '```'))
  assert.equal(out, md('', '::: code-group', '```cs [Marten]', 'class A', '  Marten', '```', '```cs [EF Core]', 'class A', '  EfCore', '```', ':::', ''))
})

test('elseif chains name each case precisely', () => {
  const out = transform(md('```cs', '<!--#if (IsMarten && Identity) -->', 'a', '<!--#elseif (IsMarten) -->', 'b', '<!--#elseif (Identity) -->', 'c', '<!--#else -->', 'd', '<!--#endif -->', '```'))
  for (const label of ['Marten, with accounts', 'Marten, without accounts', 'EF Core, with accounts', 'EF Core, without accounts']) {
    assert.ok(out.includes(`[${label}]`), label)
  }
})

test('a code block with many variants is shown once, each optional line labelled', () => {
  const lines = ['```']
  for (const symbol of ['Identity', 'Saas', 'IsMarten', 'IncludeTests', 'Aspire']) {
    lines.push(`<!--#if (${symbol}) -->`, `${symbol}/`, '<!--#endif -->')
  }
  lines.push('```')
  const out = transform(md(...lines))
  assert.doesNotMatch(out, /code-group/)
  assert.match(out, /Saas\/\s+\(With organisations\)/)
  assert.match(out, /IncludeTests\/\s+\(With the tests\)/)
})

test('unknown symbols fail loudly rather than vanish', () => {
  assert.throws(() => transform(md('<!--#if (Billing) -->', 'x', '<!--#endif -->')), /Unknown template symbol "Billing"/)
})

test("every page of the app's docs transforms without leaving a marker", () => {
  const root = new URL('../../', import.meta.url)
  const pages = readdirSync(new URL('docs.app/', root), { recursive: true })
    .filter((f) => f.endsWith('.md')).map((f) => `docs.app/${f}`)
  for (const page of [...pages, 'README.app.md', 'deploy/README.md']) {
    const out = transform(readFileSync(new URL(page, root), 'utf8'))
    assert.doesNotMatch(out, /<!--#/, page)
  }
})

test('a condition whose text starts with a blank line is a paragraph of its own', () => {
  const out = transform(md('You need Docker.', '<!--#if (Aspire) -->', '', 'With Aspire, one command.', '<!--#endif -->', '', 'Then run it.'))
  assert.match(out, /^You need Docker\.\n\n::: info With Aspire\nWith Aspire, one command\.\n:::/)
  assert.doesNotMatch(out, /Without Aspire/)
})

test('sentences every variant shares are shown once, outside the boxes', () => {
  const out = transform(md('', 'Shared sentence.', '<!--#if (Identity) -->', 'With accounts, more.', '<!--#endif -->', 'Shared end.', ''))
  assert.match(out, /^\s*Shared sentence\.\n\n::: info With accounts\nWith accounts, more\.\n:::\n\nShared end\.\s*$/)
})
