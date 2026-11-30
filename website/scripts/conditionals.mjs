// Turns the template's conditional markers (<!--#if (Identity) --> ... <!--#endif -->) into
// something a reader of the online docs can follow, since one page there covers every option:
// - a list item or table row gets a badge naming the options it's for;
// - a code block that differs by option becomes a code group, one tab per variant;
// - anything else goes in a box titled with the options it's for.

const DIMENSIONS = ['persistence', 'auth', 'tests', 'aspire']

const VALUES = {
  persistence: ['marten', 'efcore'],
  auth: ['saas', 'identity', 'none'],
  tests: [true, false],
  aspire: [false, true],
}

// The template.json symbols the docs use, each with the option it depends on.
const SYMBOLS = {
  IsMarten: ['persistence', (c) => c.persistence === 'marten'],
  IsEfCore: ['persistence', (c) => c.persistence === 'efcore'],
  Identity: ['auth', (c) => c.auth !== 'none'],
  Saas: ['auth', (c) => c.auth === 'saas'],
  IncludeTests: ['tests', (c) => c.tests],
  Aspire: ['aspire', (c) => c.aspire],
}

const MARKER = /^\s*<!--#(if|elseif|elif|else|endif)\b\s*(?:\((.*)\))?\s*-->\s*$/

export function parse(text) {
  const root = { children: [] }
  const stack = []
  const current = () => (stack.length ? stack.at(-1).branches.at(-1).children : root.children)
  text.split('\n').forEach((line, index) => {
    const m = line.match(MARKER)
    if (!m) {
      current().push(line)
      return
    }
    const [, kind, expr] = m
    if (kind === 'if') {
      const node = { branches: [{ expr, children: [] }] }
      current().push(node)
      stack.push(node)
    } else if (!stack.length) {
      throw new Error(`Line ${index + 1}: #${kind} without #if`)
    } else if (kind === 'endif') {
      stack.pop()
    } else {
      stack.at(-1).branches.push({ expr: kind === 'else' ? null : expr, children: [] })
    }
  })
  if (stack.length) throw new Error('#if without #endif')
  return root.children
}

function evaluate(expr, combo) {
  const js = expr.replace(/[A-Za-z_]\w*/g, (name) => {
    if (!(name in SYMBOLS)) throw new Error(`Unknown template symbol "${name}" in "${expr}"`)
    return String(SYMBOLS[name][1](combo))
  })
  if (!/^[\s()!&|truefals]*$/.test(js)) throw new Error(`Unsupported condition "${expr}"`)
  return Function(`return (${js})`)()
}

function dimensionsOf(items, found = new Set()) {
  for (const item of items) {
    if (typeof item === 'string') continue
    for (const branch of item.branches) {
      for (const name of branch.expr?.match(/[A-Za-z_]\w*/g) ?? []) {
        if (!(name in SYMBOLS)) throw new Error(`Unknown template symbol "${name}"`)
        found.add(SYMBOLS[name][0])
      }
      dimensionsOf(branch.children, found)
    }
  }
  return DIMENSIONS.filter((d) => found.has(d))
}

function combinations(dimensions) {
  let combos = [{ persistence: 'marten', auth: 'saas', tests: true, aspire: false }]
  for (const d of dimensions) combos = combos.flatMap((c) => VALUES[d].map((v) => ({ ...c, [d]: v })))
  return combos
}

function describeAuth(values) {
  const key = [...values].sort().join(',')
  return {
    none: 'without accounts',
    identity: 'with accounts, without organisations',
    saas: 'with organisations',
    'identity,saas': 'with accounts',
    'identity,none': 'without organisations',
    'none,saas': 'without accounts or with organisations',
  }[key]
}

// Names the options a set of combinations has in common, such as "Marten, with accounts".
export function describe(combos, dimensions) {
  const parts = []
  for (const d of dimensions) {
    const values = [...new Set(combos.map((c) => c[d]))]
    if (values.length === VALUES[d].length) continue
    if (d === 'persistence') parts.push(values.map((v) => (v === 'marten' ? 'Marten' : 'EF Core')).join(' or '))
    if (d === 'auth') parts.push(describeAuth(values))
    if (d === 'tests') parts.push(values[0] ? 'with the tests' : 'without the tests')
    if (d === 'aspire') parts.push(values[0] ? 'with Aspire' : 'without Aspire')
  }
  const text = parts.join(', ') || 'every app'
  return text[0].toUpperCase() + text.slice(1)
}

// The lines as the template would generate them for one combination.
function generate(items, combo) {
  return items.flatMap((item) => {
    if (typeof item === 'string') return [item]
    const branch = item.branches.find((b) => b.expr === null || evaluate(b.expr, combo))
    return branch ? generate(branch.children, combo) : []
  })
}

const FENCE = /^(\s*)(`{3,}|~{3,})(.*)$/

function trimBlank(lines) {
  let start = 0
  let end = lines.length
  while (start < end && !lines[start].trim()) start++
  while (end > start && !lines[end - 1].trim()) end--
  return lines.slice(start, end)
}

function deepestContainer(lines) {
  return Math.max(2, ...lines.map((l) => l.match(/^\s*(:{3,})/)?.[1].length ?? 0))
}

function badge(label) {
  return `<Badge type="info" text="${label}" />`
}

const LIST_ITEM = /^(\s*)([-*+]|\d+[.)])(\s+)/

function renderBranch(lines, label) {
  const body = trimBlank(lines)
  if (!body.length) return []
  const first = body[0].match(LIST_ITEM)
  if (first) {
    const indent = first[1].length
    const isList = body.every((l) => !l.trim() || (l.match(/^\s*/)[0].length > indent) || LIST_ITEM.test(l))
    if (isList) {
      // Each badged item's wrapped lines are joined into one: with a component at its start, Vue
      // would drop the space where the lines break.
      const out = []
      let joining = false
      for (const l of body) {
        const m = l.match(LIST_ITEM)
        if (m && m[1].length === indent) {
          out.push(l.replace(LIST_ITEM, `$1$2$3${badge(label)} `))
          joining = true
        } else if (joining && l.trim() && !LIST_ITEM.test(l) && !/^\s*(`{3,}|~{3,}|\|)/.test(l)) {
          out[out.length - 1] += ` ${l.trim()}`
        } else {
          out.push(l)
          joining = false
        }
      }
      return out
    }
  }
  if (body.every((l) => l.startsWith('|')) && !body.some((l) => /^\|\s*:?-{3,}/.test(l))) {
    return body.map((l) => l.replace(/^\|\s*/, `| ${badge(label)} `))
  }
  const colons = ':'.repeat(deepestContainer(body) + 1)
  return ['', `${colons} info ${label}`, ...body, colons, '']
}

function renderCondition(node) {
  const dimensions = dimensionsOf([node])
  const combos = combinations(dimensions)
  const taken = combos.map((c) => node.branches.findIndex((b) => b.expr === null || evaluate(b.expr, c)))
  return node.branches.flatMap((branch, i) => {
    const when = combos.filter((_, k) => taken[k] === i)
    if (!when.length) return []
    return renderBranch(render(branch.children), describe(when, dimensions))
  })
}

// Every line of every variant, with the options a line is for at its end. Used for code blocks
// such as a folder tree, where many independent lines would make too many tabs.
function annotate(items) {
  const SEP = '\u0000'
  const walk = (list) => list.flatMap((item) => {
    if (typeof item === 'string') return [item]
    const dimensions = dimensionsOf([item])
    const combos = combinations(dimensions)
    const taken = combos.map((c) => item.branches.findIndex((b) => b.expr === null || evaluate(b.expr, c)))
    return item.branches.flatMap((branch, i) => {
      const when = combos.filter((_, k) => taken[k] === i)
      if (!when.length) return []
      const label = describe(when, dimensions)
      return walk(branch.children).map((l) => (l.trim() && !l.includes(SEP) ? `${l}${SEP}${label}` : l))
    })
  })
  const lines = walk(items)
  const width = Math.max(...lines.map((l) => l.split(SEP)[0].length)) + 2
  return lines.map((l) => {
    const [text, label] = l.split(SEP)
    return label ? `${text.padEnd(width)}(${label})` : text
  })
}

function renderFence(opening, items, closing) {
  const dimensions = dimensionsOf(items)
  const variants = new Map()
  for (const combo of combinations(dimensions)) {
    const text = generate(items, combo).join('\n')
    if (!variants.has(text)) variants.set(text, [])
    variants.get(text).push(combo)
  }
  if (variants.size === 1) return [opening, ...variants.keys(), closing]
  if (variants.size > 4) return [opening, ...annotate(items), closing]
  const [, indent, ticks, info] = opening.match(FENCE)
  const lang = info.trim().split(/\s+/)[0] || 'text'
  const out = ['', `${indent}::: code-group`]
  for (const [text, combos] of variants) {
    out.push(`${indent}${ticks}${lang} [${describe(combos, dimensions)}]`, ...(text ? text.split('\n') : []), `${indent}${ticks}`)
  }
  out.push(`${indent}:::`, '')
  return out
}

// Whether a condition's text starts a block of its own (a list item, table row, heading or code
// block), rather than carrying on a paragraph.
function startsBlock(node) {
  const first = node.branches.flatMap((b) => b.children).find((c) => typeof c !== 'string' || c.trim())
  return typeof first === 'string' && (LIST_ITEM.test(first) || /^\s*(\||#|`{3,}|~{3,})/.test(first))
}

// Whether every branch with text starts (or ends) with a blank line: then the condition's text is
// a paragraph of its own in every app, even with no blank line outside the markers.
function separated(node, end) {
  const branches = node.branches.map((b) => b.children).filter((c) => c.some((l) => typeof l !== 'string' || l.trim()))
  return branches.length > 0 && branches.every((c) => isBlank(end === 'start' ? c[0] : c.at(-1)))
}

// A paragraph with a condition inside it, shown whole for each set of options it reads
// differently for. A list item with one inside it is shown once for each, with a badge.
function renderParagraph(segment) {
  const dimensions = dimensionsOf(segment)
  const variants = new Map()
  for (const combo of combinations(dimensions)) {
    const text = trimBlank(generate(segment, combo)).join('\n')
    if (!variants.has(text)) variants.set(text, [])
    variants.get(text).push(combo)
  }
  if (variants.size === 1) return [...variants.keys()]
  if (typeof segment[0] === 'string' && LIST_ITEM.test(segment[0])) {
    return [...variants].flatMap(([text, combos]) => (text ? renderBranch(text.split('\n'), describe(combos, dimensions)) : []))
  }
  // Lines every variant shares at the start or the end, up to a sentence's end, are shown once,
  // outside the boxes, so a box holds only what differs.
  const texts = [...variants.keys()].map((t) => t.split('\n'))
  const endsSentence = (line) => /[.:!?]\)?$/.test(line.trim())
  let head = 0
  while (texts.every((t) => t.length > head && t[head] === texts[0][head])) head++
  while (head > 0 && !endsSentence(texts[0][head - 1])) head--
  let tail = 0
  while (texts.every((t) => t.length > head + tail && t.at(-1 - tail) === texts[0].at(-1 - tail))) tail++
  while (tail > 0 && !texts.every((t) => t.length - tail <= head || endsSentence(t.at(-1 - tail)))) tail--
  const boxes = [...variants].flatMap(([text, combos]) => {
    const middle = trimBlank(text.split('\n').slice(head, tail ? -tail : undefined)).join('\n')
    return middle ? ['', `::: info ${describe(combos, dimensions)}`, middle, ':::', ''] : []
  })
  return [...texts[0].slice(0, head), ...boxes, ...(tail ? texts[0].slice(-tail) : [])]
}

const isBlank = (line) => typeof line === 'string' && !line.trim()

// A line that can't be part of a paragraph: a code block's fence, or an HTML comment (such as the
// tutorial's "<!-- file: ... -->").
const endsParagraph = (line) => typeof line === 'string' && /^\s*(`{3,}|~{3,}|<!--)/.test(line)

export function render(items) {
  const out = []
  for (let i = 0; i < items.length; i++) {
    const item = items[i]
    if (typeof item !== 'string') {
      const prev = out.at(-1)
      const joinsPrevious = prev !== undefined && prev.trim() && !/^\s*(#|:::|`{3,}|~{3,})/.test(prev)
        && !separated(item, 'start')
      const joinsNext = i + 1 < items.length && !isBlank(items[i + 1]) && !endsParagraph(items[i + 1])
        && !separated(item, 'end')
      if ((joinsPrevious || joinsNext) && !startsBlock(item)) {
        let start = out.length
        while (start > 0 && out[start - 1].trim() && !/^\s*(#|:::)/.test(out[start - 1])) start--
        // Inside a list, only the list item the condition is in.
        let item = out.length - 1
        while (item >= start && !LIST_ITEM.test(out[item])) item--
        const inItem = item >= start
        if (inItem) start = item
        let end = i
        while (end + 1 < items.length && !isBlank(items[end + 1]) && !endsParagraph(items[end + 1])
          && !(inItem && typeof items[end + 1] === 'string' && LIST_ITEM.test(items[end + 1]))) end++
        out.push(...renderParagraph([...out.splice(start), ...items.slice(i, end + 1)]))
        i = end
        continue
      }
      out.push(...renderCondition(item))
      continue
    }
    const fence = item.match(FENCE)
    if (!fence) {
      out.push(item)
      continue
    }
    // Collect the code block up to its closing fence, conditions and all.
    const close = new RegExp(`^\\s*${fence[2][0]}{${fence[2].length},}\\s*$`)
    let j = i + 1
    while (j < items.length && !(typeof items[j] === 'string' && close.test(items[j]))) j++
    if (j >= items.length) throw new Error(`Unclosed code block: ${item}`)
    out.push(...renderFence(item, items.slice(i + 1, j), items[j]))
    i = j
  }
  return out
}

export function transform(text) {
  return render(parse(text)).join('\n').replace(/\n{3,}/g, '\n\n')
}
