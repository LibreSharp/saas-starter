import type { Params } from 'react-router'
import type { PageHandle } from '../../components/PageMeta'
import { appName } from '../../lib/appName'
import { findEntry } from '../../lib/content'
import { sections, type SectionId } from '../../lib/contentFiles'
import { siteUrl } from '../../lib/site'

// What a content route (routes/blog.tsx, routes/blog-post.tsx...) says about its page, for search
// engines and shared links: the title for <title> (PageMeta), and a `meta` that replaces the app's
// default tags (root.tsx) for that page with its own description, link preview (Open Graph, Twitter),
// structured data (JSON-LD: the article, its author and dates, and the breadcrumb trail) and the
// link to the section's RSS feed. Addresses are complete: see lib/site.ts.

type Tag = Record<string, unknown>

const absolute = (address: string) => (address.startsWith('/') ? `${siteUrl}${address}` : address)

const feed = (section: SectionId): Tag => ({
  tagName: 'link',
  rel: 'alternate',
  type: 'application/rss+xml',
  title: `${appName}: ${sections.find((s) => s.id === section)!.title}`,
  href: `${siteUrl}/${section}/feed.xml`,
})

function tags(title: string, description: string, type: string, path: string, image?: string): Tag[] {
  return [
    { name: 'description', content: description },
    { property: 'og:type', content: type },
    { property: 'og:title', content: title },
    { property: 'og:description', content: description },
    { property: 'og:url', content: `${siteUrl}${path}` },
    ...(image ? [{ property: 'og:image', content: absolute(image) }, { name: 'twitter:image', content: absolute(image) }] : []),
    { name: 'twitter:card', content: image ? 'summary_large_image' : 'summary' },
  ]
}

const breadcrumbs = (items: { name: string; path: string }[]): Tag => ({
  '@type': 'BreadcrumbList',
  itemListElement: items.map((item, index) => ({
    '@type': 'ListItem',
    position: index + 1,
    name: item.name,
    item: `${siteUrl}${item.path}`,
  })),
})

export function indexRoute(section: SectionId) {
  const { title, description } = sections.find((s) => s.id === section)!
  return {
    handle: { title, index: true } satisfies PageHandle,
    meta: () => [
      ...tags(`${title} · ${appName}`, description, 'website', `/${section}`),
      feed(section),
      {
        'script:ld+json': {
          '@context': 'https://schema.org',
          '@graph': [
            { '@type': 'CollectionPage', name: title, description, url: `${siteUrl}/${section}` },
            breadcrumbs([{ name: appName, path: '/' }, { name: title, path: `/${section}` }]),
          ],
        },
      },
    ],
  }
}

export function postRoute(section: SectionId) {
  const parent = sections.find((s) => s.id === section)!
  return {
    handle: { title: ({ slug }: Params) => findEntry(section, slug)?.title, index: true } satisfies PageHandle,
    meta: ({ params }: { params: Params }): Tag[] => {
      const entry = findEntry(section, params.slug)
      if (!entry) return []
      return [
        ...tags(`${entry.title} · ${appName}`, entry.description, 'article', entry.path, entry.image),
        { property: 'article:published_time', content: entry.date },
        ...(entry.updated ? [{ property: 'article:modified_time', content: entry.updated }] : []),
        ...(entry.author ? [{ name: 'author', content: entry.author }] : []),
        feed(section),
        {
          'script:ld+json': {
            '@context': 'https://schema.org',
            '@graph': [
              {
                '@type': section === 'blog' ? 'BlogPosting' : 'Article',
                headline: entry.title,
                description: entry.description,
                url: `${siteUrl}${entry.path}`,
                mainEntityOfPage: `${siteUrl}${entry.path}`,
                datePublished: entry.date,
                dateModified: entry.updated ?? entry.date,
                ...(entry.image ? { image: absolute(entry.image) } : {}),
                ...(entry.author ? { author: { '@type': 'Person', name: entry.author } } : {}),
                publisher: { '@type': 'Organization', name: appName },
              },
              breadcrumbs([
                { name: appName, path: '/' },
                { name: parent.title, path: `/${section}` },
                { name: entry.title, path: entry.path },
              ]),
            ],
          },
        },
      ]
    },
  }
}
