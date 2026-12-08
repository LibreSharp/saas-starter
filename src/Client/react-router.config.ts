import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { writeFile } from 'node:fs/promises'
import { join } from 'node:path'
import type { Config } from '@react-router/dev/config'
import { appName } from './src/lib/appName.ts'
import { expandPages, readEntry, sections, sortEntries } from './src/lib/contentFiles.ts'
import { pages as declared } from './src/pages.ts'

// The Markdown files in content/ (src/lib/contentFiles.ts): each one is a page, listed in
// src/pages.ts by its section's patterns ("/blog/:slug") and here by its real address.
const entries = sortEntries(
  sections.flatMap((section) =>
    (existsSync(join('content', section.id)) ? readdirSync(join('content', section.id), { withFileTypes: true }) : [])
      .filter((file) => file.isFile() && file.name.endsWith('.md'))
      .map((file) => readEntry(join('content', section.id, file.name), readFileSync(join('content', section.id, file.name), 'utf8'))),
  ),
)
const pages = expandPages(declared, entries).map((page) => {
  const entry = entries.find((e) => e.path === page.path)
  return entry ? { ...page, lastModified: entry.updated ?? entry.date } : page
})

// React Router's framework mode, as a single-page app (no rendering server): the build writes
// real HTML for the public pages (`index: true` in src/pages.ts), which the API serves as static
// files and a CDN can cache, and a fallback page that starts the app for every other page.
export default {
  appDirectory: 'src',
  buildDirectory: 'dist',
  ssr: false,
  prerender: pages.filter((page) => page.index).map((page) => page.path),
  // The API reads the list of pages (client-routes.json) to answer 404 for any other path, and to
  // list the public ones in sitemap.xml; and the content pages (client-content.json) for each
  // section's RSS feed.
  async buildEnd({ reactRouterConfig }) {
    const client = join(reactRouterConfig.buildDirectory, 'client')
    await writeFile(join(client, 'client-routes.json'), JSON.stringify(pages))
    const feeds = sections.map(({ id, title, description }) => ({
      path: `/${id}`,
      title: `${appName}: ${title}`,
      description,
      entries: entries.filter((entry) => entry.section === id).map(({ body: _body, ...entry }) => entry),
    }))
    await writeFile(join(client, 'client-content.json'), JSON.stringify(feeds.filter((feed) => feed.entries.length > 0)))
  },
} satisfies Config
