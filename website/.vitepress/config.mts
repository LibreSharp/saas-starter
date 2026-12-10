import { readFileSync } from 'node:fs'
import { defineConfig } from 'vitepress'
import { withMermaid } from 'vitepress-plugin-mermaid'
import llmstxt from 'vitepress-plugin-llms'

// Written by scripts/prepare.mjs, which runs before every build.
const { version, sidebar, sources } = JSON.parse(readFileSync(new URL('../src/site.json', import.meta.url), 'utf8'))
const repo = 'https://github.com/LibreSharp/saas-starter'
const home = 'https://libresharp.github.io/saas-starter'

// withMermaid draws ```mermaid code blocks as diagrams, as GitHub does.
export default withMermaid(defineConfig({
  title: 'LibreSharp SaaS Starter',
  description: 'A free, open-source dotnet new template for SaaS apps: WolverineFx, PostgreSQL and React.',
  base: process.env.DOCS_BASE ?? '/',
  outDir: process.env.DOCS_OUT_DIR ?? '.vitepress/dist',
  srcDir: 'src',
  cleanUrls: true,
  ignoreDeadLinks: 'localhostLinks',
  // Files in head aren't rewritten for `base` (each version's docs have their own folder).
  head: [
    ['meta', { name: 'docsearch:version', content: version }],
    ['link', { rel: 'icon', href: `${process.env.DOCS_BASE ?? '/'}favicon.ico`, sizes: '32x32' }],
    ['link', { rel: 'icon', type: 'image/svg+xml', href: `${process.env.DOCS_BASE ?? '/'}favicon.svg` }],
    ['link', { rel: 'apple-touch-icon', href: `${process.env.DOCS_BASE ?? '/'}apple-touch-icon.png` }],
  ],
  // llms.txt and llms-full.txt: the docs as plain Markdown, for AI coding assistants
  // (https://llmstxt.org/). Every page also has a .md copy next to it.
  vite: { plugins: [llmstxt()] },
  // Pages from the template's app docs live in docs.app/, not website/ (scripts/prepare.mjs).
  transformPageData(pageData) {
    pageData.frontmatter.source ??= sources[pageData.relativePath] ?? `website/pages/${pageData.relativePath}`
  },
  themeConfig: {
    nav: [
      { text: 'Why', link: '/why' },
      { text: 'Get started', link: '/getting-started' },
      { text: 'Features', link: '/features' },
      { text: 'Built with it', link: '/built-with' },
      { text: 'Guide', link: '/guide/' },
      { text: 'Upgrading', link: '/upgrading/' },
      { text: 'Releases', link: '/releases/' },
      {
        text: version,
        items: [
          { text: 'Latest release', link: `${home}/latest/` },
          { text: 'All versions', link: `${home}/versions.html` },
          { text: 'Roadmap', link: `${repo}/blob/main/ROADMAP.md` },
        ],
      },
    ],
    sidebar,
    outline: [2, 3],
    // The page's source on main, which transformPageData (below) puts in its frontmatter. The
    // pattern runs in the browser, so it can only use the page's data, not this file's variables.
    editLink: {
      pattern: ({ frontmatter }) => `https://github.com/LibreSharp/saas-starter/edit/main/${frontmatter.source}`,
      text: 'Edit this page on GitHub',
    },
    search: { provider: 'local' },
    socialLinks: [{ icon: 'github', link: repo }],
    footer: {
      message: `Documentation for ${version}. Released under the MIT licence.`,
      copyright: 'Part of <a href="https://libresharp.github.io">LibreSharp</a>.',
    },
  },
}))
