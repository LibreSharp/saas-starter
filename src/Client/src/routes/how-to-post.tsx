import { useParams } from 'react-router'
import { ContentPage } from '../features/content/ContentPages'
import { postRoute } from '../features/content/contentRoute'

// Public: one of the section's pages (content/how-to/<slug>.md), pre-rendered to HTML (pages.ts).
const route = postRoute('how-to')
export const handle = route.handle
export const meta = route.meta

export default function HowToPostRoute() {
  return <ContentPage section="how-to" slug={useParams().slug} />
}
