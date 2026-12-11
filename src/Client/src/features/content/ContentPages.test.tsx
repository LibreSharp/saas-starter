import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { ContentIndexPage, ContentPage } from './ContentPages'
import { postRoute } from './contentRoute'

// Pages of the test's own, so that replacing or deleting the ones in content/ breaks nothing.
vi.mock('../../lib/content', async () => {
  const { readEntry } = await import('../../lib/contentFiles')
  const page = (file: string, title: string, description: string, body: string) =>
    readEntry(file, `---\ntitle: ${title}\ndescription: ${description}\ndate: 2026-12-10\n---\n${body}`)
  const entries = [
    page('content/blog/test-post.md', 'A test post', 'About the test post.', 'Some text.'),
    page('content/how-to/test-guide.md', 'A test guide', 'About the test guide.', '## A section\n\nSome text.'),
  ]
  return {
    entries,
    entriesIn: (section: string) => entries.filter((entry) => entry.section === section),
    findEntry: (section: string, slug: string | undefined) => entries.find((entry) => entry.section === section && entry.slug === slug),
  }
})

const inRouter = (ui: React.ReactElement) => render(<MemoryRouter>{ui}</MemoryRouter>)

describe('content pages', () => {
  it('lists a section with a link to each page', () => {
    inRouter(<ContentIndexPage section="blog" />)
    expect(screen.getByRole('heading', { level: 1, name: 'Blog' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'A test post' })).toHaveAttribute('href', '/blog/test-post')
  })

  it('shows a page: one h1, its date, and the Markdown rendered', () => {
    inRouter(<ContentPage section="how-to" slug="test-guide" />)
    expect(screen.getAllByRole('heading', { level: 1 })).toHaveLength(1)
    expect(screen.getByRole('heading', { level: 2, name: 'A section' })).toBeInTheDocument()
    expect(document.querySelector('time')).toHaveAttribute('datetime', '2026-12-10')
  })

  it('shows the not-found page for an address with no file', () => {
    inRouter(<ContentPage section="blog" slug="nope" />)
    expect(screen.getByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
  })
})

describe("a page's meta", () => {
  const tags = postRoute('blog').meta({ params: { slug: 'test-post' } })

  it('has a description, link preview and canonical-style address', () => {
    expect(tags).toContainEqual({ name: 'description', content: expect.stringContaining('test post') })
    expect(tags).toContainEqual({ property: 'og:type', content: 'article' })
    expect(tags).toContainEqual({ property: 'og:url', content: `${window.location.origin}/blog/test-post` })
  })

  it('has structured data for the post and its breadcrumbs, and the feed', () => {
    const ld = tags.find((tag) => 'script:ld+json' in tag)!['script:ld+json'] as { '@graph': { '@type': string }[] }
    expect(ld['@graph'].map((node) => node['@type'])).toEqual(['BlogPosting', 'BreadcrumbList'])
    expect(tags).toContainEqual(expect.objectContaining({ tagName: 'link', rel: 'alternate', type: 'application/rss+xml' }))
  })

  it('says nothing for an unknown page', () => {
    expect(postRoute('blog').meta({ params: { slug: 'nope' } })).toEqual([])
  })
})
