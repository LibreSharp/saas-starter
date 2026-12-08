import { useTranslation } from 'react-i18next'
import { appName } from '../lib/appName'
import { siteUrl } from '../lib/site'
import { useMatches, type Params } from 'react-router'

// What a route declares about its page, in its `handle` (see routes/): the title, and whether
// search engines may index it. Pages stay out of search results unless they say `index: true`;
// only public pages worth finding should.
export interface PageHandle {
  // A function for pages whose title comes from the address (a blog post's), or undefined while
  // there is none.
  title?: string | ((params: Params) => string | undefined)
  index?: boolean
}

// The current page's <title>, robots and canonical tags, from the deepest route with a handle.
// React moves these into the document's <head>, including in the pre-rendered HTML of public
// pages. The default description and link-preview (Open Graph) tags are in root.tsx. The
// canonical URL is complete: the build writes a placeholder that the API fills in (lib/site.ts).
export function PageMeta() {
  const { t } = useTranslation()
  const matches = useMatches()
  const handle = [...matches].reverse().find((match) => match.handle)?.handle as PageHandle | undefined
  const pathname = matches.at(-1)?.pathname ?? '/'
  const params = matches.at(-1)?.params ?? {}
  const own = typeof handle?.title === 'function' ? handle.title(params) : handle?.title
  // A title like "Members · Organisation" is translated part by part (titles in the resource
  // files); a part with no translation shows as written.
  const translated = own?.split(' · ').map((part) => t(`titles.${part}`, { defaultValue: part }))
  const title = translated ? `${translated.join(' · ')} · ${appName}` : appName

  return (
    <>
      <title>{title}</title>
      {handle?.index ? (
        <link rel="canonical" href={`${siteUrl}${pathname === '/' ? '/' : pathname.replace(/\/$/, '')}`} />
      ) : (
        <meta name="robots" content="noindex" />
      )}
    </>
  )
}
