import { readFileSync } from 'node:fs'
import { defineConfig } from 'vitepress'
import { withMermaid } from 'vitepress-plugin-mermaid'

// Written by scripts/prepare.mjs, which runs before every build.
const { version, sidebar } = JSON.parse(readFileSync(new URL('../src/site.json', import.meta.url), 'utf8'))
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
  head: [['meta', { name: 'docsearch:version', content: version }]],
  themeConfig: {
    nav: [
      { text: 'Get started', link: '/getting-started' },
      { text: 'Features', link: '/features' },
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
    search: { provider: 'local' },
    socialLinks: [{ icon: 'github', link: repo }],
    footer: {
      message: `Documentation for ${version}. Released under the MIT licence.`,
      copyright: 'Part of <a href="https://libresharp.github.io">LibreSharp</a>.',
    },
  },
}))
