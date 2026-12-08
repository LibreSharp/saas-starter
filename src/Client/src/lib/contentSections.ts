import { sections } from './contentFiles'

// Which sections have pages, without loading the pages: the footer on every page asks, so this
// only lists the files (the Markdown itself is in lib/content.ts, loaded by the content pages).
const files = Object.keys(import.meta.glob('../../content/*/*.md'))

export const sectionsWithPages = sections.filter((section) => files.some((file) => file.includes(`/content/${section.id}/`)))
