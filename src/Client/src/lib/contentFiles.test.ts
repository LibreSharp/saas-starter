import { describe, expect, it } from 'vitest'
import { expandPages, parseContent, readEntry, sortEntries } from './contentFiles'

const file = (extra = '') => `---\ntitle: "Sharing: a guide"\ndescription: How to share.\ndate: 2027-01-15\nauthor: Wayne\n${extra}---\n\nHello **world**.\n`

describe('parseContent', () => {
  it('reads the front matter and the body', () => {
    expect(parseContent('blog', 'sharing', file())).toEqual({
      section: 'blog',
      slug: 'sharing',
      path: '/blog/sharing',
      title: 'Sharing: a guide',
      description: 'How to share.',
      date: '2027-01-15',
      author: 'Wayne',
      updated: undefined,
      image: undefined,
      body: 'Hello **world**.',
    })
  })

  it('reads the optional updated date and image', () => {
    const entry = parseContent('blog', 'x', file('updated: 2027-02-01\nimage: /og/x.png\n'))
    expect(entry.updated).toBe('2027-02-01')
    expect(entry.image).toBe('/og/x.png')
  })

  it('says which file and what is wrong', () => {
    expect(() => parseContent('blog', 'x', 'no front matter')).toThrow(/content\/blog\/x\.md must start with/)
    expect(() => parseContent('blog', 'x', '---\ntitle: A\ndate: 2027-01-01\n---\n')).toThrow(/needs a description/)
    expect(() => parseContent('blog', 'x', file().replace('2027-01-15', '15/01/2027'))).toThrow(/date must look like/)
  })
})

describe('readEntry', () => {
  it('takes the section and slug from the path', () => {
    expect(readEntry('../../content/how-to/start.md', file())).toMatchObject({ section: 'how-to', slug: 'start', path: '/how-to/start' })
  })

  it('refuses a folder that is not a section', () => {
    expect(() => readEntry('content/news/a.md', file())).toThrow(/one of: how-to, blog/)
  })
})

describe('expandPages', () => {
  const declared = [{ path: '/' }, { path: '/blog' }, { path: '/blog/:slug' }, { path: '/how-to' }, { path: '/how-to/:slug' }]
  const entries = [readEntry('content/blog/a.md', file()), readEntry('content/blog/b.md', file())]

  it('lists each page by its address, and leaves out sections with no pages', () => {
    expect(expandPages(declared, entries).map((p) => p.path)).toEqual(['/', '/blog', '/blog/a', '/blog/b'])
  })
})

describe('sortEntries', () => {
  it('puts the newest first', () => {
    const older = readEntry('content/blog/a.md', file())
    const newer = readEntry('content/blog/b.md', file().replace('2027-01-15', '2027-03-01'))
    expect(sortEntries([older, newer]).map((e) => e.slug)).toEqual(['b', 'a'])
  })
})
