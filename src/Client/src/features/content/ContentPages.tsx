import Markdown, { type Components } from 'react-markdown'
import { Link } from 'react-router'
import { NotFound } from '../../components/NotFound'
import { entriesIn, findEntry } from '../../lib/content'
import { sections, type SectionId } from '../../lib/contentFiles'
import { formatDate } from '../../lib/format'

// The Markdown's elements, styled like the rest of the app. Raw HTML in the files isn't rendered
// (react-markdown ignores it), so a page can't run scripts.
const components: Components = {
  h2: (props) => <h2 className="mt-10 mb-3 text-xl font-semibold tracking-tight text-balance" {...props} />,
  h3: (props) => <h3 className="mt-8 mb-2 text-lg font-semibold tracking-tight text-balance" {...props} />,
  p: (props) => <p className="my-4 leading-relaxed text-pretty" {...props} />,
  ul: (props) => <ul className="my-4 list-disc space-y-1.5 pl-6" {...props} />,
  ol: (props) => <ol className="my-4 list-decimal space-y-1.5 pl-6" {...props} />,
  blockquote: (props) => <blockquote className="my-4 border-l-2 pl-4 text-muted-foreground italic" {...props} />,
  hr: (props) => <hr className="my-8" {...props} />,
  img: ({ alt, ...props }) => <img alt={alt ?? ''} loading="lazy" className="my-6 h-auto max-w-full rounded-md border" {...props} />,
  pre: (props) => <pre className="my-4 overflow-x-auto rounded-md bg-muted p-4 text-sm" {...props} />,
  code: (props) => <code className="rounded bg-muted px-1 py-0.5 font-mono text-[0.9em] [pre_&]:bg-transparent [pre_&]:p-0" {...props} />,
  a: ({ href, children }) =>
    href?.startsWith('/') ? (
      <Link to={href} className="underline underline-offset-4">
        {children}
      </Link>
    ) : (
      <a href={href} className="underline underline-offset-4" rel="noreferrer">
        {children}
      </a>
    ),
}

// A date without a time, shown as that day wherever the reader is.
const day = (date: string) => formatDate(new Date(`${date}T12:00:00`))

const frame = 'mx-auto max-w-3xl px-6 py-12 sm:py-16'

// /blog, /how-to: the section's pages, newest first.
export function ContentIndexPage({ section }: { section: SectionId }) {
  const { title, description } = sections.find((s) => s.id === section)!
  const entries = entriesIn(section)
  if (entries.length === 0) return <NotFound />
  return (
    <div className={frame}>
      <h1 className="text-3xl font-semibold tracking-tight text-balance sm:text-4xl">{title}</h1>
      <p className="mt-2 text-muted-foreground">{description}</p>
      <ul className="mt-10 space-y-8">
        {entries.map((entry) => (
          <li key={entry.slug}>
            <h2 className="text-xl font-semibold tracking-tight">
              <Link to={entry.path} className="underline-offset-4 hover:underline">
                {entry.title}
              </Link>
            </h2>
            <p className="mt-1 text-sm text-muted-foreground">
              <time dateTime={entry.date}>{day(entry.date)}</time>
              {entry.author && ` · ${entry.author}`}
            </p>
            <p className="mt-2 text-pretty">{entry.description}</p>
          </li>
        ))}
      </ul>
    </div>
  )
}

// /blog/my-post, /how-to/my-guide: one Markdown file, with its title, date and author above it.
export function ContentPage({ section, slug }: { section: SectionId; slug: string | undefined }) {
  const entry = findEntry(section, slug)
  if (!entry) return <NotFound />
  const parent = sections.find((s) => s.id === section)!
  return (
    <article className={frame}>
      <p className="mb-6 text-sm">
        <Link to={`/${section}`} className="text-muted-foreground underline underline-offset-4">
          {parent.title}
        </Link>
      </p>
      <h1 className="text-3xl font-semibold tracking-tight text-balance sm:text-4xl">{entry.title}</h1>
      <p className="mt-2 text-sm text-muted-foreground">
        <time dateTime={entry.date}>{day(entry.date)}</time>
        {entry.author && ` · ${entry.author}`}
      </p>
      <div className="mt-8">
        <Markdown components={components}>{entry.body}</Markdown>
      </div>
    </article>
  )
}
