// Public content pages (how-tos, a blog): Markdown files in content/<section>/<slug>.md, each with
// a front matter block (title, description, date, author). This file only reads and lists them, in
// plain TypeScript, so the page components (lib/content.ts) and the build (react-router.config.ts)
// share it. See docs/how-to/add-content-pages.md.

// A section is a folder in content/ and the first part of its pages' addresses:
// content/blog/my-post.md is /blog/my-post, listed at /blog. Add a section here, and its routes in
// routes.ts and pages.ts (copy the blog's).
export const sections = [
  { id: 'how-to', title: 'How-to guides', description: 'Step-by-step guides.' },
  { id: 'blog', title: 'Blog', description: 'News and notes.' },
] as const

export type SectionId = (typeof sections)[number]['id']

export interface ContentMeta {
  section: SectionId
  slug: string
  // The page's address, such as "/blog/my-post".
  path: string
  title: string
  description: string
  // YYYY-MM-DD
  date: string
  author?: string
  // YYYY-MM-DD, when the page last changed in a way readers would care about (for search engines).
  updated?: string
  // A picture for link previews and search results: an address, or a path such as /og/post.png
  // (a file in public/).
  image?: string
}

export interface ContentEntry extends ContentMeta {
  // The Markdown after the front matter.
  body: string
}

// The front matter is lines of "key: value" between two "---" lines; a value may be in quotes.
export function parseContent(section: SectionId, slug: string, raw: string): ContentEntry {
  const where = `content/${section}/${slug}.md`
  const match = /^---\r?\n([\s\S]*?)\r?\n---[ \t]*(?:\r?\n|$)([\s\S]*)$/.exec(raw.replace(/^﻿/, ''))
  if (!match) throw new Error(`${where} must start with a front matter block between two "---" lines`)
  const fields: Record<string, string> = {}
  for (const line of match[1].split(/\r?\n/)) {
    if (!line.trim() || line.trimStart().startsWith('#')) continue
    const pair = /^([A-Za-z][\w-]*):\s*(.*)$/.exec(line)
    if (!pair) throw new Error(`${where}: can't read the front matter line "${line}" (use "key: value")`)
    fields[pair[1]] = pair[2].trim().replace(/^(["'])(.*)\1$/, '$2')
  }
  for (const key of ['title', 'description', 'date']) {
    if (!fields[key]) throw new Error(`${where}: front matter needs a ${key}`)
  }
  for (const key of ['date', 'updated']) {
    if (fields[key] && (!/^\d{4}-\d{2}-\d{2}$/.test(fields[key]) || Number.isNaN(Date.parse(fields[key])))) {
      throw new Error(`${where}: ${key} must look like 2027-01-31`)
    }
  }
  return {
    section,
    slug,
    path: `/${section}/${slug}`,
    title: fields.title,
    description: fields.description,
    date: fields.date,
    author: fields.author || undefined,
    updated: fields.updated || undefined,
    image: fields.image || undefined,
    body: match[2].trim(),
  }
}

// An entry from a file's path ("…/content/blog/my-post.md") and its text.
export function readEntry(file: string, raw: string): ContentEntry {
  const match = /content\/([^/\\]+)[/\\]([^/\\]+)\.md$/.exec(file)
  const section = sections.find((s) => s.id === match?.[1])
  if (!match || !section) {
    throw new Error(`${file}: content goes in content/<section>/<name>.md, where the section is one of: ${sections.map((s) => s.id).join(', ')}`)
  }
  return parseContent(section.id, match[2], raw)
}

// Newest first.
export function sortEntries<T extends ContentMeta>(entries: T[]): T[] {
  return [...entries].sort((a, b) => b.date.localeCompare(a.date) || a.title.localeCompare(b.title))
}

// pages.ts lists a section's two routes as patterns ("/blog", "/blog/:slug"); the build pre-renders
// and the API serves real addresses. A section with no files has no pages at all.
export function expandPages<P extends { path: string }>(pages: P[], entries: ContentMeta[]): P[] {
  return pages.flatMap((page) => {
    const section = sections.find((s) => page.path === `/${s.id}` || page.path === `/${s.id}/:slug`)
    if (!section) return [page]
    const own = entries.filter((entry) => entry.section === section.id)
    if (own.length === 0) return []
    return page.path.endsWith('/:slug') ? own.map((entry) => ({ ...page, path: entry.path })) : [page]
  })
}
