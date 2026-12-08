// Builds the site's pages (src/) for one version of the template:
// - the generated app's docs (docs.app/, README.app.md, deploy/README.md) from a checkout of
//   that version, with the template's conditions shown as labels (see conditionals.mjs);
// - the release notes (docs/releases/) from the same checkout;
// - the pages written for the site (pages/), from this checkout, so upgrade guides written later
//   appear on older versions' sites too.
//
// Usage: node scripts/prepare.mjs [--source <template checkout>] [--version <tag>]
// The source defaults to this repository; the version to DOCS_VERSION, else "main".
import { promises as fs, existsSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { transform } from './conditionals.mjs'

const REPO = 'https://github.com/LibreSharp/saas-starter'
const site = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const args = process.argv.slice(2)
const option = (name) => (args.includes(name) ? args[args.indexOf(name) + 1] : undefined)
const source = path.resolve(option('--source') ?? path.join(site, '..'))
const version = option('--version') ?? process.env.DOCS_VERSION ?? 'main'
const out = path.join(site, 'src')

// Where each generated-app file is in the template, and where its page goes on the site.
const appToTemplate = (p) =>
  p.startsWith('docs/') ? `docs.app/${p.slice(5)}`
  : { 'README.md': 'README.app.md', 'AGENTS.md': 'AGENTS.app.md', 'CLAUDE.md': 'CLAUDE.app.md' }[p] ?? p
const appToSite = (p) =>
  p === 'docs/README.md' ? 'guide/index.md'
  : p.startsWith('docs/') ? `guide/${p.slice(5)}`
  : { 'README.md': 'guide/overview.md', 'deploy/README.md': 'guide/deploy-to-a-server.md' }[p]

async function exists(p) {
  return fs.access(p).then(() => true, () => false)
}

async function files(dir, prefix = '') {
  if (!(await exists(dir))) return []
  const entries = await fs.readdir(dir, { withFileTypes: true })
  const nested = await Promise.all(entries.map((e) =>
    e.isDirectory() ? files(path.join(dir, e.name), `${prefix}${e.name}/`) : [`${prefix}${e.name}`]))
  return nested.flat()
}

// A file's name in the template: an app's Foo.cs may be Foo.Marten.cs and Foo.EfCore.cs there.
function templateFile(p) {
  if (!p.endsWith('.cs') || existsSync(path.join(source, p))) return p
  const marten = p.replace(/\.cs$/, '.Marten.cs')
  return existsSync(path.join(source, marten)) ? marten : p
}

// Links between the app's docs become links between pages; links to the app's other files go
// to the template's source on GitHub, at this version.
function rewriteLinks(text, appPath) {
  const sitePath = appToSite(appPath)
  return text.replace(/\]\(([^)\s]+)\)/g, (whole, target) => {
    if (/^([a-z]+:|#|\/)/i.test(target)) return whole
    const [file, hash] = target.split('#')
    const resolved = path.posix.normalize(path.posix.join(path.posix.dirname(appPath), file))
    const page = appToSite(resolved)
    let link
    if (page) {
      link = path.posix.relative(path.posix.dirname(sitePath), page)
      if (!link.startsWith('.')) link = `./${link}`
    } else {
      const kind = path.posix.extname(resolved) ? 'blob' : 'tree'
      link = `${REPO}/${kind}/${version}/${templateFile(appToTemplate(resolved))}`
    }
    return `](${link}${hash ? `#${hash}` : ''})`
  })
}

// Text outside code that Vue would take for a tag or an interpolation.
function escapeForVue(text) {
  let inFence = false
  return text.split('\n').map((line) => {
    if (/^\s*(`{3,}|~{3,})/.test(line)) inFence = !inFence
    if (inFence) return line
    return line.split(/(`+[^`]*`+)/).map((part, i) =>
      i % 2 ? part : part.replace(/\{\{/g, '&#123;&#123;').replace(/<([A-Z][A-Za-z]*)>/g, '&lt;$1&gt;')).join('')
  }).join('\n')
}

// Each page's source file in the repository, for its "Edit this page" link.
const sources = {}

// The app's README as the site's "A generated app" page: a title that isn't the app's name, an
// opening for every option (parts/overview-intro.md), and without the README's sections
// that only make sense in an app (its list of the docs, which the sidebar has, and where the app
// came from).
async function overview(text) {
  const intro = await fs.readFile(path.join(site, 'parts/overview-intro.md'), 'utf8')
  const appOnly = ['Documentation', 'Created from a template']
  const sections = text.split(/^(?=## )/m).filter((s) => !appOnly.some((h) => s.startsWith(`## ${h}\n`)))
  // The README's own opening paragraph says what the intro already does.
  sections[0] = sections[0].replace(/^# .*\n/, '# A generated app\n').replace(/(:::\n)[\s\S]*$/, `$1\n${intro}\n`)
  return sections.join('')
}

async function writePage(sitePath, text) {
  const target = path.join(out, sitePath)
  await fs.mkdir(path.dirname(target), { recursive: true })
  await fs.writeFile(target, text)
}

const appDocs = [
  ...(await files(path.join(source, 'docs.app'))).filter((f) => f.endsWith('.md')).map((f) => `docs/${f}`),
  'README.md',
  'deploy/README.md',
]

await fs.rm(out, { recursive: true, force: true })

const note = `::: tip What this page covers
Every choice of \`--Persistence\`, \`--Auth\`, \`--IncludeTests\` and \`--Aspire\`: a label says
which options a part is for. The copy in your app's \`docs/\` folder has only the parts for yours.
\`ApiHost\` stands for your app's name.
:::
`

for (const appPath of appDocs) {
  const from = path.join(source, appToTemplate(appPath))
  if (!(await exists(from))) continue
  let text = transform(await fs.readFile(from, 'utf8'))
  text = escapeForVue(rewriteLinks(text, appPath))
  // The note goes after the page's title.
  text = text.replace(/^(# .*\n)\n*/, `$1\n${note}\n`)
  if (appPath === 'README.md') text = await overview(text)
  // The docs' index speaks to one app ("the options this app was created with"); on the site, the
  // note above says what the pages cover.
  if (appPath === 'docs/README.md') text = text.replace(/^(How ApiHost works[^.]*\.)[^#]*?\n\n/m, '$1\n\n')
  // The reference pages are generated from the code's comments, so there's no page to edit.
  if (appPath.startsWith('docs/reference/')) text = `---\neditLink: false\n---\n\n${text}`
  await writePage(appToSite(appPath), text)
  sources[appToSite(appPath)] = appToTemplate(appPath)
}

// Release notes.
const releaseFiles = (await files(path.join(source, 'docs/releases'))).filter((f) => /^v[\d.]+\.md$/.test(f))
const releases = releaseFiles.map((f) => f.slice(0, -3))
  .sort((a, b) => b.slice(1).localeCompare(a.slice(1), undefined, { numeric: true }))
for (const release of releases) {
  const text = await fs.readFile(path.join(source, 'docs/releases', `${release}.md`), 'utf8')
  const titled = /^# /.test(text) ? text : `# ${release}\n\n${text}`
  await writePage(`releases/${release}.md`, escapeForVue(rewriteLinks(titled, `docs/releases/${release}.md`)))
  sources[`releases/${release}.md`] = `docs/releases/${release}.md`
}
await writePage('releases/index.md', [
  '---', 'editLink: false', '---', '',
  '# Release notes', '',
  `Each version's changes, and what to know when updating an app to it. See [Upgrading](../upgrading/) for how.`, '',
  ...releases.map((r) => `- [${r}](./${r}.md)`), '',
  `Versions before v0.4.0 are described in the [roadmap](${REPO}/blob/main/ROADMAP.md#released).`, '',
].join('\n'))

// The pages written for the site.
for (const page of await files(path.join(site, 'pages'))) {
  const from = path.join(site, 'pages', page)
  await fs.mkdir(path.dirname(path.join(out, page)), { recursive: true })
  await fs.copyFile(from, path.join(out, page))
  if (page.endsWith('.md')) sources[page] = `website/pages/${page}`
}

// The guide's sidebar follows the docs' own index.
const index = await fs.readFile(path.join(out, 'guide/index.md'), 'utf8')
const guideGroups = []
for (const line of index.split('\n')) {
  const heading = line.match(/^## (.+)/)
  if (heading) guideGroups.push({ text: heading[1], items: [] })
  const link = line.match(/^\s*- (?:<Badge[^>]*> )?\[([^\]]+)\]\(\.\/([^)#]+)\.md\)/)
  if (link && guideGroups.length) guideGroups.at(-1).items.push({ text: link[1], link: `/guide/${link[2]}` })
}
const upgrading = (await files(path.join(site, 'pages/upgrading')))
  .filter((f) => /^v[\d.]+\.md$/.test(f)).map((f) => f.slice(0, -3))
  .sort((a, b) => b.slice(1).localeCompare(a.slice(1), undefined, { numeric: true }))
// The docs' own "Start here" (the tutorial and architecture, in newer versions) joins the site's.
const startHere = guideGroups[0]?.text === 'Start here' ? guideGroups.shift().items : []
const sidebar = {
  '/guide/': [
    { text: 'Start here', items: [
      { text: 'Generate an app', link: '/guide/generate' },
      { text: 'A generated app', link: '/guide/overview' },
      { text: 'All the docs', link: '/guide/' },
      ...startHere,
    ] },
    ...guideGroups,
    { text: 'Production', items: [{ text: 'Deploy to a server', link: '/guide/deploy-to-a-server' }] },
  ],
  '/upgrading/': [{ text: 'Upgrading', items: [
    { text: 'How to upgrade', link: '/upgrading/' },
    { text: 'Versioning', link: '/upgrading/versioning' },
    ...upgrading.map((v) => ({ text: `To ${v}`, link: `/upgrading/${v}` })),
  ] }],
  '/releases/': [{ text: 'Release notes', items: [
    { text: 'All releases', link: '/releases/' },
    ...releases.map((r) => ({ text: r, link: `/releases/${r}` })),
  ] }],
}
await fs.writeFile(path.join(out, 'site.json'), JSON.stringify({ version, sidebar, sources }, null, 2))
console.log(`Prepared the docs for ${version} from ${source}: ${appDocs.length} app pages, ${releases.length} release notes.`)
