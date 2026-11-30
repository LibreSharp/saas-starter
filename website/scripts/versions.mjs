// Updates the published site's root (the gh-pages branch) after a version's docs are added:
// versions.json and versions.html list every version, newest first, and the root redirects to
// latest/. Prints the newest version, so the workflow knows whether to update latest/.
// Usage: node scripts/versions.mjs <checkout of gh-pages>
import { promises as fs } from 'node:fs'
import path from 'node:path'

const root = path.resolve(process.argv[2] ?? '.')
const newestFirst = (a, b) => b.slice(1).localeCompare(a.slice(1), undefined, { numeric: true })
const versions = (await fs.readdir(root, { withFileTypes: true }))
  .filter((e) => e.isDirectory() && /^v\d+\.\d+\.\d+$/.test(e.name)).map((e) => e.name).sort(newestFirst)

await fs.writeFile(path.join(root, 'versions.json'), `${JSON.stringify(versions, null, 2)}\n`)
await fs.writeFile(path.join(root, '.nojekyll'), '')
await fs.writeFile(path.join(root, 'index.html'), `<!doctype html>
<meta charset="utf-8">
<title>LibreSharp SaaS Starter</title>
<meta http-equiv="refresh" content="0; url=latest/">
<link rel="canonical" href="latest/">
<a href="latest/">The latest documentation</a>
`)
await fs.writeFile(path.join(root, 'versions.html'), `<!doctype html>
<html lang="en">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Versions · LibreSharp SaaS Starter</title>
<style>
  :root { color-scheme: light dark; --fg: #213547; --bg: #fff; --link: #3451b2; --muted: #67676c; }
  @media (prefers-color-scheme: dark) { :root { --fg: #dfdfd6; --bg: #1b1b1f; --link: #a8b1ff; --muted: #98989f; } }
  body { font: 16px/1.6 system-ui, sans-serif; color: var(--fg); background: var(--bg); max-width: 40rem; margin: 3rem auto; padding: 0 16px; }
  a { color: var(--link); } p { color: var(--muted); } li { margin: .25rem 0; }
</style>
<h1>LibreSharp SaaS Starter documentation</h1>
<p>Read the docs for the version your app was generated from, or the latest to see what's new.</p>
<ul>
  <li><a href="latest/">Latest (${versions[0] ?? 'none yet'})</a></li>
${versions.map((v) => `  <li><a href="${v}/">${v}</a></li>`).join('\n')}
</ul>
`)
console.log(versions[0] ?? '')
