import type { ReactNode } from 'react'
import { operator } from './operator'

// The frame of a legal page (terms, privacy policy): a readable column, the title, when it last
// changed, and its sections. Pre-rendered to HTML at build time, so it uses no hooks or data.
export function LegalDocument({ title, children }: { title: string; children: ReactNode }) {
  return (
    <article className="mx-auto max-w-3xl px-6 py-12 sm:py-16">
      <h1 className="text-3xl font-semibold tracking-tight text-balance sm:text-4xl">{title}</h1>
      <p className="mt-2 text-sm text-muted-foreground">Last updated {operator.updated}</p>
      <div className="mt-8 space-y-8">{children}</div>
    </article>
  )
}

// One numbered-by-hand section: a heading and its paragraphs and lists.
export function LegalSection({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="space-y-3 text-sm leading-relaxed text-pretty [&_ul]:list-disc [&_ul]:space-y-1.5 [&_ul]:pl-5">
      <h2 className="text-lg font-semibold tracking-tight">{title}</h2>
      {children}
    </section>
  )
}
