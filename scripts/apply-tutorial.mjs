// Applies the code in a generated app's docs/tutorial.md (and the how-tos that build on it) to that app, the way a reader would, so
// scripts/check-tutorial.sh can build and test the result. A code block preceded by a comment
// says what to do with it:
//
//   <!-- file: path -->   the block is the whole file (created, or replaced).
//   <!-- edit: path -->   the block shows lines already in the file, with new lines among them.
//                         Its first line found in the file (exactly once) anchors it: new lines
//                         before that go in before it; after it, a line that matches the file's
//                         next line is context, and any other is inserted.
//
// Lines are compared without their indentation. Usage: node scripts/apply-tutorial.mjs <app folder>
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs'
import { dirname, join } from 'node:path'

const app = process.argv[2]
if (!app) {
  console.error('Usage: node scripts/apply-tutorial.mjs <app folder>')
  process.exit(1)
}

// The tutorial, then the how-tos that build on it, where the app has them (--Auth saas).
const documents = ['docs/tutorial.md', 'docs/how-to/add-mcp-tools.md'].filter((d) => existsSync(join(app, d)))
const steps = []
for (const document of documents) {
  const lines = readFileSync(join(app, document), 'utf8').split('\n')
  for (let i = 0; i < lines.length; i++) {
    const m = lines[i].match(/^<!-- (file|edit): (\S+) -->$/)
    if (!m) continue
    let j = i + 1
    while (j < lines.length && !lines[j].trim()) j++
    const fence = lines[j]?.match(/^(`{3,})/)
    if (!fence) throw new Error(`${document} line ${i + 1}: "${lines[i]}" isn't followed by a code block`)
    let k = j + 1
    while (k < lines.length && lines[k] !== fence[1]) k++
    steps.push({ kind: m[1], path: m[2], block: lines.slice(j + 1, k), where: `${document} line ${i + 1}` })
    i = k
  }
}

const same = (a, b) => a.trim() === b.trim()

function edit(file, block, where) {
  const anchorInBlock = block.findIndex((l) => l.trim() && file.some((f) => same(f, l)))
  if (anchorInBlock < 0) throw new Error(`${where}: none of the block's lines are in the file`)
  const matches = file.flatMap((f, n) => (same(f, block[anchorInBlock]) ? [n] : []))
  if (matches.length !== 1) throw new Error(`${where}: "${block[anchorInBlock].trim()}" is in the file ${matches.length} times`)
  const out = file.slice(0, matches[0])
  out.push(...block.slice(0, anchorInBlock))
  let cursor = matches[0]
  for (const l of block.slice(anchorInBlock)) {
    if (cursor < file.length && same(file[cursor], l)) out.push(file[cursor++])
    else out.push(l)
  }
  out.push(...file.slice(cursor))
  return out
}

for (const step of steps) {
  const path = join(app, step.path)
  const where = `${step.where} (${step.kind} ${step.path})`
  if (step.kind === 'file') {
    mkdirSync(dirname(path), { recursive: true })
    writeFileSync(path, step.block.join('\n') + '\n')
  } else {
    if (!existsSync(path)) throw new Error(`${where}: the file doesn't exist`)
    writeFileSync(path, edit(readFileSync(path, 'utf8').split('\n'), step.block, where).join('\n'))
  }
  console.log(`${step.kind === 'file' ? 'Wrote ' : 'Edited'} ${step.path}`)
}
