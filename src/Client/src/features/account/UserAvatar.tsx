import { useEffect, useState } from 'react'
import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { useAuthOptions } from '../auth/authQueries'
import { gravatarUrl, initials } from './pictures'

type Size = 'sm' | 'default' | 'lg'

// Someone's picture: the one they uploaded, else their Gravatar (when the app allows it, see
// Pictures:Gravatar), else their initials. Decorative: their name is always shown beside it.
export function UserAvatar({
  email,
  name,
  pictureUrl,
  size = 'default',
  className,
}: {
  email: string
  name?: string | null
  pictureUrl?: string | null
  size?: Size
  className?: string
}) {
  const gravatar = useGravatar(pictureUrl ? null : email)
  const src = pictureUrl ?? gravatar ?? undefined
  return (
    <Avatar size={size} className={className} aria-hidden="true">
      {src && <AvatarImage src={src} alt="" referrerPolicy="no-referrer" />}
      <AvatarFallback>{initials(name || email)}</AvatarFallback>
    </Avatar>
  )
}

// An organisation's logo, else its initials.
export function OrganisationAvatar({
  name,
  logoUrl,
  size = 'default',
  className,
}: {
  name: string
  logoUrl?: string | null
  size?: Size
  className?: string
}) {
  return (
    <Avatar size={size} className={className} aria-hidden="true">
      {logoUrl && <AvatarImage src={logoUrl} alt="" />}
      <AvatarFallback>{initials(name)}</AvatarFallback>
    </Avatar>
  )
}

function useGravatar(email: string | null): string | null {
  const options = useAuthOptions()
  const enabled = options.data?.gravatar === true && !!email
  const [url, setUrl] = useState<{ email: string; url: string } | null>(null)

  useEffect(() => {
    if (!enabled || !email) return
    let current = true
    void gravatarUrl(email).then((value) => {
      if (current) setUrl({ email, url: value })
    })
    return () => {
      current = false
    }
  }, [enabled, email])

  return enabled && url?.email === email ? url.url : null
}
