import { readEntry, sortEntries, type ContentEntry, type SectionId } from './contentFiles'

// Every Markdown file in content/, read when the app is built and put in the page's code.
const files = import.meta.glob<string>('../../content/*/*.md', { query: '?raw', import: 'default', eager: true })

export const entries: ContentEntry[] = sortEntries(Object.entries(files).map(([file, raw]) => readEntry(file, raw)))

export const entriesIn = (section: SectionId) => entries.filter((entry) => entry.section === section)

export const findEntry = (section: SectionId, slug: string | undefined) =>
  entries.find((entry) => entry.section === section && entry.slug === slug)
