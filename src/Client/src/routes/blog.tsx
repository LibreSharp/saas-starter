import { ContentIndexPage } from '../features/content/ContentPages'
import { indexRoute } from '../features/content/contentRoute'

// Public: the section's pages (content/blog/*.md), pre-rendered to HTML (pages.ts).
const route = indexRoute('blog')
export const handle = route.handle
export const meta = route.meta

export default function BlogRoute() {
  return <ContentIndexPage section="blog" />
}
