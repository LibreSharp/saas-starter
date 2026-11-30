// Writes the reference pages (docs.app/reference/): every configuration setting, HTTP endpoint and
// message handler, read from the source of apps generated in each combination of --Persistence and
// --Auth. What only some options have gets a template condition, so each app's copy lists only its
// own, and the site labels them. Run by scripts/generate-reference.sh; don't edit the pages.
//
//   node scripts/reference.mjs <output folder> marten-none=<app> marten-identity=<app> ...
//
// Settings come from the options classes (a class with `const string SectionName`), their
// properties and the comments above them, with defaults from the code or appsettings.json.
// Endpoints come from [WolverineGet] and the like, with [Authorize] on the method or its class.
// Handlers are classes named *Handler with a Handle method; the message is its first parameter.
import { readFileSync, readdirSync, statSync, writeFileSync, mkdirSync, existsSync } from 'node:fs'
import { join, relative } from 'node:path'

const [outDir, ...appArgs] = process.argv.slice(2)
if (!outDir || !appArgs.length) {
  console.error('Usage: node scripts/reference.mjs <output folder> <persistence>-<auth>=<app folder> ...')
  process.exit(1)
}
const apps = appArgs.map((a) => {
  const [combo, dir] = a.split('=')
  const [persistence, auth] = combo.split('-')
  return { combo, persistence, auth, dir }
})
const COMBOS = apps.map((a) => a.combo)

// ---- Reading the source ----

function csFiles(dir, root = dir) {
  return readdirSync(dir).flatMap((name) => {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) return ['bin', 'obj', 'Generated'].includes(name) ? [] : csFiles(full, root)
    return name.endsWith('.cs') ? [full] : []
  })
}

function sourcesOf(app) {
  const src = join(app.dir, 'src/ApiHost')
  return csFiles(src).map((file) => ({
    path: relative(app.dir, file).replaceAll('\\', '/'),
    lines: readFileSync(file, 'utf8').split('\n'),
  }))
}

// The // comment lines just above line i (skipping attributes), joined into one paragraph.
function commentAbove(lines, i) {
  let j = i - 1
  while (j >= 0 && /^\s*\[/.test(lines[j])) j--
  const comment = []
  while (j >= 0 && /^\s*\/\/(?!\/)/.test(lines[j])) comment.unshift(lines[j--].replace(/^\s*\/\/\s?/, ''))
  return comment.join(' ').replace(/\s+/g, ' ').trim()
}

// Attribute lines just above line i.
function attributesAbove(lines, i) {
  const attributes = []
  for (let j = i - 1; j >= 0 && (/^\s*\[/.test(lines[j]) || /^\s*\/\//.test(lines[j])); j--) {
    if (/^\s*\[/.test(lines[j])) attributes.push(lines[j].trim())
  }
  return attributes
}

// Every class and enum, with its members' lines (the class's own, not nested types').
function typesOf(files) {
  const classes = new Map()
  const enums = new Map()
  for (const file of files) {
    const text = file.lines.join('\n')
    for (const m of text.matchAll(/^\s*(?:public |internal )?(?:sealed |static |partial )*(class|record|enum)\s+(\w+)[^{;]*\{/gm)) {
      let depth = 0
      let k = m.index + m[0].length - 1
      const start = k
      for (; k < text.length; k++) {
        if (text[k] === '{') depth++
        else if (text[k] === '}' && --depth === 0) break
      }
      const body = text.slice(start + 1, k)
      if (m[1] === 'enum') {
        enums.set(m[2], body.split(',').map((v) => v.replace(/\/\/.*$/gm, '').trim().split(/\s*=/)[0]).filter(Boolean))
        continue
      }
      // The lines at the class's own depth.
      const lines = []
      let d = 0
      for (const line of body.split('\n')) {
        if (d === 0) lines.push(line)
        for (const ch of line.replace(/\/\/.*$/, '').replace(/"(?:[^"\\]|\\.)*"/g, '""')) {
          if (ch === '{') d++
          else if (ch === '}') d--
        }
      }
      if (!classes.has(m[2])) classes.set(m[2], { lines, file: file.path })
    }
  }
  return { classes, enums }
}

// ---- Settings ----

const PROPERTY = /^\s*public\s+(?!const |static |override |abstract )([\w<>[\],.? ]+?)\s+(\w+)\s*\{\s*get;\s*(?:set|init);\s*\}\s*(?:=\s*(.+?);)?\s*$/

function defaultOf(initializer, type, enums) {
  if (initializer === undefined) {
    if (/^bool\??$/.test(type)) return 'false'
    if (/^(int|long|double|decimal)$/.test(type)) return '0'
    return ''
  }
  const value = initializer.trim()
  if (/^(\[\]|new\(\)|new \w+\(\)|null|string\.Empty|""|Array\.Empty<.+>\(\))$/.test(value)) return ''
  const literal = value.match(/^"(.*)"$/)
  if (literal) return literal[1]
  const member = value.match(/^(\w+)\.(\w+)$/)
  if (member && enums.has(member[1])) return member[2]
  if (/^[\d\s*+.]+$/.test(value)) {
    const n = Function(`return (${value})`)()
    const mb = 1024 * 1024
    return n >= mb && n % mb === 0 ? `${n} (${n / mb} MB)` : String(n)
  }
  // TimeSpans as configuration writes them: [d.]hh:mm:ss.
  const span = value.match(/^(?:TimeSpan\.From(Days|Hours|Minutes|Seconds)\((\d+)\)|(\d+)\.(Days|Hours|Minutes|Seconds)\(\))$/)
  if (span) {
    const unit = span[1] ?? span[4]
    const seconds = Number(span[2] ?? span[3]) * { Days: 86400, Hours: 3600, Minutes: 60, Seconds: 1 }[unit]
    const pad = (x) => String(x).padStart(2, '0')
    const days = Math.floor(seconds / 86400)
    const rest = seconds % 86400
    return `${days ? `${days}.` : ''}${pad(Math.floor(rest / 3600))}:${pad(Math.floor((rest % 3600) / 60))}:${pad(rest % 60)}`
  }
  return value
}

function settingsOf(app, files, { classes, enums }) {
  const config = JSON.parse(readFileSync(join(app.dir, 'src/ApiHost/appsettings.json'), 'utf8'))
  const lookup = (key) => key.split(':').reduce((o, k) => (o && typeof o === 'object' ? o[k] : undefined), config)
  const settings = []
  const walk = (className, prefix, seen) => {
    const cls = classes.get(className)
    if (!cls || seen.has(className)) return
    cls.lines.forEach((line, i) => {
      const m = line.match(PROPERTY)
      if (!m) return
      const [, rawType, name, initializer] = m
      const type = rawType.replace(/\?$/, '').trim()
      const key = `${prefix}:${name}`
      const list = type.match(/^(?:I?List|IReadOnlyList|ICollection|IEnumerable)<(.+)>$|^(.+)\[\]$/)
      const dictionary = type.match(/^I?(?:ReadOnly)?Dictionary<\s*string\s*,\s*(.+)>$/)
      const element = list ? (list[1] ?? list[2]) : dictionary?.[1]
      if (element && classes.has(element) && classes.get(element).lines.some((l) => PROPERTY.test(l))) {
        walk(element, list ? `${key}:0` : `${key}:<name>`, new Set([...seen, className]))
        return
      }
      if (!element && classes.has(type) && classes.get(type).lines.some((l) => PROPERTY.test(l))) {
        walk(type, key, new Set([...seen, className]))
        return
      }
      const configured = lookup(key)
      const fallback = defaultOf(initializer, type, enums)
      settings.push({
        key: list ? `${key}:0` : dictionary ? `${key}:<name>` : key,
        type: enums.has(type) ? enums.get(type).join(', ') : type,
        default: configured !== undefined && typeof configured !== 'object' ? String(configured) : fallback,
        notes: commentAbove(cls.lines, i),
        file: cls.file,
      })
    })
  }
  for (const [name, cls] of classes) {
    const section = cls.lines.map((l) => l.match(/const string SectionName\s*=\s*"([^"]+)"/)?.[1]).find(Boolean)
    if (section) walk(name, section, new Set())
  }
  // Settings read without an options class.
  const all = files.map((f) => f.lines.join('\n')).join('\n')
  const extra = [
    ['ConnectionStrings:Marten', /GetConnectionString\("Marten"\)/, 'The PostgreSQL database, for Marten and Wolverine.'],
    ['ConnectionStrings:Postgres', /GetConnectionString\("Postgres"\)/, 'The PostgreSQL database, for EF Core and Wolverine.'],
    ['App:ClientUrl', /"App:ClientUrl"/, "The app's public address, such as https://app.example.com. Links in emails, passkeys and the sitemap use it; required outside Development with accounts."],
    ['Authentication:Google:ClientId', /"Authentication:Google"/, 'With ClientSecret: turns on "Continue with Google" ([how-to](../how-to/set-up-external-sign-in.md)).'],
    ['Authentication:Google:ClientSecret', /"Authentication:Google"/, ''],
    ['Authentication:GitHub:ClientId', /"Authentication:GitHub"/, 'With ClientSecret: turns on "Continue with GitHub".'],
    ['Authentication:GitHub:ClientSecret', /"Authentication:GitHub"/, ''],
    ['Accounts:AuthAttemptsPerMinute', /AuthAttemptsPerMinute/, 'Sign-in and account attempts (log in, register, password reset, two-factor codes and the like) allowed per client address per minute; more get 429 Too Many Requests.', 'int', '10'],
    ['OTEL_EXPORTER_OTLP_ENDPOINT', /OTEL_EXPORTER_OTLP_ENDPOINT/, 'Where to send traces, metrics and logs (OpenTelemetry over OTLP); unset, they are not exported.'],
  ]
  for (const [key, used, notes, type = 'string', fallback = ''] of extra) {
    if (!used.test(all)) continue
    const configured = lookup(key)
    settings.push({ key, type, default: configured !== undefined && typeof configured !== 'object' ? String(configured) : fallback, notes, file: '' })
  }
  return settings
}

// ---- Endpoints ----

const ROUTE = /\[Wolverine(Get|Post|Put|Delete|Patch|Head)\("([^"]+)"/

function accessOf(attributes) {
  const text = attributes.join(' ')
  if (/\[AllowAnonymous/.test(text)) return 'Anyone'
  if (/\[Authorize\(Roles\s*=\s*AppRoles\.Admin\)/.test(text)) return 'Admins'
  if (/\[Authorize/.test(text)) return 'Signed in'
  return undefined
}

function endpointsOf(files) {
  const endpoints = []
  for (const file of files) {
    const { lines } = file
    lines.forEach((line, i) => {
      const m = line.match(ROUTE)
      if (!m) return
      // The method's attributes, then its class's.
      let start = i
      while (start > 0 && /^\s*\[/.test(lines[start - 1])) start--
      const methodAttributes = lines.slice(start, i + 1).map((l) => l.trim())
      let c = i
      while (c >= 0 && !/^\s*(public |internal )?(static |sealed |partial )*class\s+\w+/.test(lines[c])) c--
      const classAttributes = c >= 0 ? attributesAbove(lines, c) : []
      const area = file.path.split('/').slice(2, -1).join('/')
      endpoints.push({
        method: m[1].toUpperCase(),
        path: m[2],
        access: accessOf(methodAttributes) ?? accessOf(classAttributes) ?? 'Anyone',
        notes: commentAbove(lines, start),
        area,
        file: file.path,
      })
    })
  }
  return endpoints
}

// ---- Handlers ----

function handlersOf(files) {
  const handlers = []
  const browser = []
  for (const file of files) {
    const { lines } = file
    let current = null
    lines.forEach((line, i) => {
      const cls = line.match(/^\s*(?:public |internal )?(?:static |sealed |partial )*class\s+(\w+(?:Handler|Consumer))\b/)
      if (cls) current = { name: cls[1], line: i }
      else if (/^\s*(?:public |internal )?(?:static |sealed |partial |abstract )*(class|record)\s+\w+/.test(line)) current = null
      // The parameters may start on the next line.
      const signature = /^\s*public\s+(?:static\s+)?(?:async\s+)?[\w<>[\](),.? ]+\s+(?:Handle|HandleAsync|Consume|ConsumeAsync)\s*\(/.test(line)
        ? [line, lines[i + 1] ?? ''].join(' ') : ''
      const handle = signature.match(/(?:Handle|HandleAsync|Consume|ConsumeAsync)\s*\(\s*([\w.<>]+)\s+\w+/)
      if (handle && current) {
        handlers.push({
          message: handle[1],
          handler: current.name,
          notes: commentAbove(lines, i) || commentAbove(lines, current.line),
          file: file.path,
        })
      }
      const identity = line.match(/\[MessageIdentity\("([^"]+)"\)\]/)
      if (identity) {
        const record = lines.slice(i + 1).find((l) => /\b(record|class)\s+\w+/.test(l))?.match(/\b(?:record|class)\s+(\w+)/)?.[1]
        browser.push({ name: identity[1], message: record, notes: commentAbove(lines, i), file: file.path })
      }
    })
  }
  return { handlers, browser }
}

// ---- Conditions ----

const AUTHS = ['none', 'identity', 'saas']
const PERSISTENCES = ['marten', 'efcore']

function authCondition(set) {
  const key = AUTHS.filter((a) => set.has(a)).join(',')
  return { 'none,identity,saas': '', saas: 'Saas', 'identity,saas': 'Identity', none: '!Identity', identity: 'Identity && !Saas', 'none,identity': '!Saas', 'none,saas': '!Identity || Saas' }[key]
}

function persistenceCondition(set) {
  return set.size === 2 ? '' : set.has('marten') ? 'IsMarten' : 'IsEfCore'
}

// The template condition for an item found in these combinations ('' for all of them).
function conditionFor(combos) {
  const present = new Set(combos)
  if (COMBOS.every((c) => present.has(c))) return ''
  const join = (a, b) => (a && b ? `${a.includes('||') ? `(${a})` : a} && ${b}` : a || b)
  const authsFor = (p) => new Set(AUTHS.filter((a) => present.has(`${p}-${a}`)))
  const persistences = PERSISTENCES.filter((p) => authsFor(p).size)
  const sets = persistences.map((p) => [...authsFor(p)].join(','))
  if (sets.every((x) => x === sets[0])) {
    return join(authCondition(authsFor(persistences[0])), persistenceCondition(new Set(persistences)))
  }
  return persistences.map((p) => `(${join(authCondition(authsFor(p)), persistenceCondition(new Set([p])))})`).join(' || ')
}

// Rows from every app, each once, with the combinations it's in; then written with conditions,
// consecutive rows with the same one sharing a block.
function merge(perApp, keyOf, sortKey) {
  const rows = new Map()
  for (const { combo, items } of perApp) {
    for (const item of items) {
      const key = keyOf(item)
      if (!rows.has(key)) rows.set(key, { item, combos: [] })
      if (!rows.get(key).combos.includes(combo)) rows.get(key).combos.push(combo)
    }
  }
  return [...rows.values()].sort((a, b) => sortKey(a.item).localeCompare(sortKey(b.item)) || a.combos.length - b.combos.length)
}

function withConditions(rows, render) {
  const out = []
  let open = ''
  for (const { item, combos } of rows) {
    const condition = conditionFor(combos)
    if (condition !== open) {
      if (open) out.push('<!--#endif -->')
      if (condition) out.push(`<!--#if (${condition}) -->`)
      open = condition
    }
    out.push(render(item))
  }
  if (open) out.push('<!--#endif -->')
  return out
}

// ---- Writing ----

const cell = (text) => (text ?? '').replace(/\|/g, '\\|').replace(/\s+/g, ' ').trim()
// Notes are prose: angle brackets in them (https://<account>...) mustn't read as HTML.
const prose = (text) => cell(text).replace(/</g, '&lt;').replace(/>/g, '&gt;')
const code = (text) => (text ? `\`${text}\`` : '')
const link = (file) => (file ? `[${file.split('/').pop()}](../../${file})` : '')
const header = (title, intro) => [
  `# ${title}`, '',
  '<!-- Generated by scripts/generate-reference.sh from the source: edit the code\'s comments, not this page. -->', '',
  ...intro, '',
]

const read = apps.map((app) => {
  const files = sourcesOf(app)
  const types = typesOf(files)
  return { app, files, types }
})

mkdirSync(outDir, { recursive: true })

// Configuration.
{
  const rows = merge(
    read.map(({ app, files, types }) => ({ combo: app.combo, items: settingsOf(app, files, types) })),
    (s) => `${s.key}|${s.type}|${s.default}|${s.notes}`,
    (s) => s.key,
  )
  const sections = new Map()
  for (const row of rows) {
    const section = row.item.key.includes(':') ? row.item.key.split(':')[0] : 'Other'
    if (!sections.has(section)) sections.set(section, [])
    sections.get(section).push(row)
  }
  const lines = header('Configuration', [
    'Every setting ApiHost reads, by section. Set them in `appsettings.json`,',
    '`appsettings.Production.json`, or environment variables, where `:` becomes `__`',
    '(`Jwt:SigningKey` is `Jwt__SigningKey`); a list\'s items are numbered (`Accounts:AdminEmails:0`).',
    'The defaults are the code\'s, or `appsettings.json`\'s where it sets one. [Deployment](../deployment.md)',
    'lists the ones to set in production.',
  ])
  for (const [section, sectionRows] of sections) {
    const sectionCondition = conditionFor([...new Set(sectionRows.flatMap((r) => r.combos))])
    if (sectionCondition) lines.push(`<!--#if (${sectionCondition}) -->`)
    lines.push(`## ${section}`, '', '| Setting | Type | Default | Notes |', '|---|---|---|---|')
    const inner = sectionRows.map((r) => ({ ...r, combos: r.combos }))
    const rendered = withConditions(
      sectionCondition ? inner.map((r) => ({ ...r, combos: conditionFor(r.combos) === sectionCondition ? COMBOS : r.combos })) : inner,
      (s) => `| ${code(s.key)} | ${code(cell(s.type))} | ${code(cell(s.default))} | ${prose(s.notes)}${s.file ? ` (${link(s.file)})` : ''} |`,
    )
    lines.push(...rendered, '')
    if (sectionCondition) lines.push('<!--#endif -->', '')
  }
  writeFileSync(join(outDir, 'configuration.md'), lines.join('\n').replace(/\n{3,}/g, '\n\n').trimEnd() + '\n')
}

// Endpoints.
{
  const rows = merge(
    read.map(({ app, files }) => ({ combo: app.combo, items: endpointsOf(files) })),
    (e) => `${e.method} ${e.path}|${e.access}|${e.notes}|${e.file.replace(/\.(Marten|EfCore)\.cs$/, '.cs')}`,
    (e) => `${e.area}|${e.path}|${e.method}`,
  )
  const areas = new Map()
  for (const row of rows) {
    if (!areas.has(row.item.area)) areas.set(row.item.area, [])
    areas.get(row.item.area).push(row)
  }
  const lines = header('HTTP endpoints', [
    'Every endpoint of ApiHost\'s API, by the folder its code is in. "Signed in" endpoints need an',
    'access token (`Authorization: Bearer ...`); "Admins" need the Admin role. Request and response',
    'bodies are in the OpenAPI document (`/openapi/v1.json`), which the API reference at',
    '`/scalar` shows, both in Development. The app also serves `/health/live` and `/health/ready`',
    '([observability](../observability.md)), the SignalR hub at `/api/hub`, and the React app.',
  ])
  for (const [area, areaRows] of areas) {
    const areaCondition = conditionFor([...new Set(areaRows.flatMap((r) => r.combos))])
    if (areaCondition) lines.push(`<!--#if (${areaCondition}) -->`)
    lines.push(`## ${area.replace(/^Features\//, '')}`, '', '| Endpoint | Who | Notes |', '|---|---|---|')
    lines.push(...withConditions(
      areaCondition ? areaRows.map((r) => ({ ...r, combos: conditionFor(r.combos) === areaCondition ? COMBOS : r.combos })) : areaRows,
      (e) => `| \`${e.method} ${e.path}\` | ${e.access} | ${prose(e.notes)} (${link(e.file)}) |`,
    ), '')
    if (areaCondition) lines.push('<!--#endif -->', '')
  }
  writeFileSync(join(outDir, 'endpoints.md'), lines.join('\n').replace(/\n{3,}/g, '\n\n').trimEnd() + '\n')
}

// Messages.
{
  const found = read.map(({ app, files }) => ({ combo: app.combo, ...handlersOf(files) }))
  const handlerRows = merge(
    found.map((f) => ({ combo: f.combo, items: f.handlers })),
    (h) => `${h.message}|${h.handler}|${h.notes}|${h.file.replace(/\.(Marten|EfCore)\.cs$/, '.cs')}`,
    (h) => `${h.message}|${h.handler}`,
  )
  const browserRows = merge(
    found.map((f) => ({ combo: f.combo, items: f.browser })),
    (b) => `${b.name}|${b.message}|${b.notes}`,
    (b) => b.name,
  )
  const lines = header('Messages', [
    'The messages ApiHost handles in the background, and the handlers that handle them. A message',
    'is sent by returning it from an endpoint or a handler (or with `IMessageBus`), stored with the',
    'data in the same transaction, and handled from a durable queue: see',
    '[how messages are delivered](../architecture.md#how-messages-are-delivered). One message can',
    'have several handlers, one per feature that reacts to it.',
    '',
    '## Handlers',
    '',
    '| Message | Handler | Notes |',
    '|---|---|---|',
    ...withConditions(handlerRows, (h) => `| \`${h.message}\` | ${h.handler} | ${prose(h.notes)} (${link(h.file)}) |`),
    '',
    '## Sent to browsers',
    '',
    'Pushed to the open tabs over SignalR (`/api/hub`); the client recognises each by its name.',
    '',
    '| Name | Message | Notes |',
    '|---|---|---|',
    ...withConditions(browserRows, (b) => `| \`${b.name}\` | \`${b.message}\` | ${prose(b.notes)} (${link(b.file)}) |`),
  ])
  writeFileSync(join(outDir, 'messages.md'), lines.join('\n').replace(/\n{3,}/g, '\n\n').trimEnd() + '\n')
}

for (const name of ['configuration', 'endpoints', 'messages']) {
  if (!existsSync(join(outDir, `${name}.md`))) throw new Error(`${name}.md wasn't written`)
}
console.log(`Wrote ${outDir}/configuration.md, endpoints.md and messages.md from ${COMBOS.length} apps.`)
