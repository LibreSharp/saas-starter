import { useParams } from 'react-router'
import { ContentPage } from '../features/content/ContentPages'
import { postRoute } from '../features/content/contentRoute'

// Public: one of the section's pages (content/blog/<slug>.md), pre-rendered to HTML (pages.ts).
const route = postRoute('blog')
export const handle = route.handle
export const meta = route.meta

export default function BlogPostRoute() {
  return <ContentPage section="blog" slug={useParams().slug} />
}
