import { Link } from 'react-router'
import { sectionsWithPages } from '../../lib/contentSections'

// Footer links to the content sections that have pages (content/<section>/*.md).
export function ContentLinks() {
  return (
    <>
      {sectionsWithPages.map((section) => (
        <Link key={section.id} to={`/${section.id}`} className="underline underline-offset-4">
          {section.title}
        </Link>
      ))}
    </>
  )
}
