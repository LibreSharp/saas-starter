import { useRef, useState, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { preparePicture } from './pictures'
import { useTranslation } from 'react-i18next'

interface Action<T> {
  mutate: (value: T) => void
  isPending: boolean
  error: Error | null
}

// Choose, replace or remove a picture (a profile picture or an organisation logo). The chosen
// file is cropped to its middle square and resized in the browser before it's uploaded.
export function PicturePicker({
  preview,
  hasPicture,
  upload,
  remove,
  label,
  help,
}: {
  preview: ReactNode
  hasPicture: boolean
  upload: Action<Blob>
  remove: Action<void>
  label: string
  help?: string
}) {
  const { t } = useTranslation()
  const input = useRef<HTMLInputElement>(null)
  const [error, setError] = useState<string | null>(null)
  const busy = upload.isPending || remove.isPending
  const message = error ?? upload.error?.message ?? remove.error?.message

  async function choose(file: File | undefined) {
    if (!file) return
    setError(null)
    try {
      upload.mutate(await preparePicture(file))
    } catch (e) {
      setError(e instanceof Error ? e.message : t('picture.readFailed'))
    } finally {
      // Choosing the same file again should upload it again.
      if (input.current) input.current.value = ''
    }
  }

  return (
    <div className="flex items-center gap-4">
      {preview}
      <div className="space-y-2">
        <div className="flex flex-wrap gap-2">
          <Button type="button" variant="outline" size="sm" disabled={busy} onClick={() => input.current?.click()}>
            {hasPicture ? t('picture.change', { label }) : t('picture.upload', { label })}
          </Button>
          {hasPicture && (
            <Button type="button" variant="ghost" size="sm" disabled={busy} onClick={() => remove.mutate()}>
              {t('common.remove')}
            </Button>
          )}
          <input
            ref={input}
            type="file"
            accept="image/png,image/jpeg,image/webp,image/gif"
            className="sr-only"
            aria-label={t('picture.choose', { label })}
            tabIndex={-1}
            onChange={(e) => void choose(e.target.files?.[0])}
          />
        </div>
        {help && <p className="text-xs text-muted-foreground">{help}</p>}
        {message && (
          <p role="alert" className="text-sm text-destructive">
            {message}
          </p>
        )}
      </div>
    </div>
  )
}
