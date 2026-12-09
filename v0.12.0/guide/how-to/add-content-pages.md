---
url: /saas-starter/v0.12.0/guide/how-to/add-content-pages.md
---
# Add how-to pages and a blog

::: tip What this page covers
Every choice of `--Persistence`, `--Auth`, `--IncludeTests` and `--Aspire`: a label says
which options a part is for. The copy in your app's `docs/` folder has only the parts for yours.
`ApiHost` stands for your app's name.
:::

Pages anyone can read without signing in (guides, a blog) are Markdown files, not React
components. They're rendered to plain HTML when the client is built, so search engines read them
without running JavaScript, and they're in `sitemap.xml`. Keeping them on the app's own domain
helps its search ranking.

## Add a page

Create `src/Client/content/<section>/<name>.md`. The two sections are `how-to` (guides, at
`/how-to/<name>`) and `blog` (posts, at `/blog/<name>`). Start the file with front matter:

```markdown
---
title: Sharing with a family
description: One or two sentences, shown in search results and when the page is shared.
date: 2027-01-15
author: Your name
updated: 2027-02-01
image: /og/sharing.png
---

The page, in Markdown: headings, **bold**, lists, [links](/pricing), images and code.
```

* `title`, `description` and `date` (`YYYY-MM-DD`) are required; the build fails, naming the file,
  if one is missing or the date is wrong.
* `author`, `updated` (when it last changed in a way readers care about) and `image` (a picture
  for link previews, in `src/Client/public/` or a full address) are optional.
* Start headings at `##`: the title is the page's one `<h1>`.
* Raw HTML in a file isn't rendered. Link to your own pages with a path (`/pricing`), which
  navigates without reloading.

The example files, `content/how-to/getting-started.md` and `content/blog/hello.md`, are there to
be replaced. A section with no files has no pages, no footer link and no feed.

## What search engines get

Each page is pre-rendered with its own `<title>`, description, canonical address, link preview
(Open Graph and Twitter tags) and structured data (schema.org `BlogPosting` or `Article`, with the
author, dates and a breadcrumb trail). Each section's list page is a `CollectionPage`.

* **`sitemap.xml`** lists every page, with `<lastmod>` from `updated` (or `date`).
* **An RSS feed** for each section at `/<section>/feed.xml` (the blog's: `/blog/feed.xml`), linked
  from its pages so readers and crawlers find it.
* **Complete addresses.** The build doesn't know your site's address, so it leaves a placeholder in
  the HTML, which the API fills in when it serves a page: with `App:ClientUrl` if you set it,
  otherwise the address the visitor used. Set `App:ClientUrl` in production, so that every address
  is the one you want indexed.

## Add a section

A section is a folder in `content/` and an entry in `sections` in `src/Client/src/lib/contentFiles.ts`
(its title and description). Then copy the blog's four lines in `src/Client/src/routes.ts` and
`pages.ts` (and the other two variants), and its two route files (`routes/blog.tsx`,
`routes/blog-post.tsx`), changing the name. Section titles aren't in the resource files; they're
written in English with the content.

## Limits

* Every file of a section is in the code of its pages, so keep to hundreds of pages, not
  thousands.
* Pages are in one language. To write them in another, write the files in it.
