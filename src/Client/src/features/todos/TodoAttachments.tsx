import { useRef, useState } from 'react'
import { PaperclipIcon, XIcon } from 'lucide-react'
import type { components } from '@/lib/api/schema'
import { Button } from '@/components/ui/button'
import { formatSize } from '@/lib/formatSize'
import { downloadAttachment, useAttachFile, useRemoveAttachment } from './todoQueries'
import { useTranslation } from 'react-i18next'

type Attachment = components['schemas']['TodoAttachment']

// "Attach file" beside a Todo: picks a file and uploads it (see useAttachFile).
export function AttachFileButton({ todoId, title, onError }: { todoId: string; title: string; onError: (message: string | null) => void }) {
  const { t } = useTranslation()
  const input = useRef<HTMLInputElement>(null)
  const attach = useAttachFile(todoId)

  function attachChosenFile(event: React.ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0]
    // Cleared, so choosing the same file again (after an error) still uploads it.
    event.target.value = ''
    if (!file) return
    onError(null)
    attach.mutate(file, { onError: (error) => onError(error.message) })
  }

  return (
    <>
      {/* The button opens it, so it's hidden from screen readers and the tab order. */}
      <input ref={input} type="file" className="sr-only" tabIndex={-1} aria-hidden onChange={attachChosenFile} />
      <Button
        variant="link"
        type="button"
        className="h-auto px-0"
        aria-label={t('todos.attachTo', { title })}
        disabled={attach.isPending}
        onClick={() => input.current?.click()}
      >
        {attach.isPending ? t('todos.uploading') : t('todos.attach')}
      </Button>
    </>
  )
}

// A Todo's files: each downloads when clicked, and can be removed.
export function AttachmentList({ todoId, attachments, onError }: { todoId: string; attachments: Attachment[]; onError: (message: string | null) => void }) {
  const { t } = useTranslation()
  const remove = useRemoveAttachment(todoId)
  const [downloading, setDownloading] = useState<string | null>(null)

  if (attachments.length === 0) return null

  async function download(attachment: Attachment) {
    onError(null)
    setDownloading(attachment.id)
    try {
      await downloadAttachment(todoId, attachment.id)
    } catch (error) {
      onError((error as Error).message)
    } finally {
      setDownloading(null)
    }
  }

  return (
    <ul className="mt-2 space-y-1" aria-label={t('todos.attachments')}>
      {attachments.map((attachment) => (
        <li key={attachment.id} className="flex items-center gap-2 text-sm">
          <PaperclipIcon className="size-3.5 shrink-0 text-muted-foreground" aria-hidden />
          <Button
            variant="link"
            type="button"
            className="h-auto min-w-0 justify-start truncate px-0 font-normal"
            disabled={downloading === attachment.id}
            onClick={() => void download(attachment)}
          >
            {attachment.fileName}
          </Button>
          <span className="shrink-0 text-muted-foreground">{formatSize(Number(attachment.size))}</span>
          <Button
            variant="ghost"
            size="icon-xs"
            type="button"
            className="shrink-0"
            aria-label={t('todos.removeAttachment', { name: attachment.fileName })}
            disabled={remove.isPending}
            onClick={() => remove.mutate(attachment.id, { onError: (error) => onError(error.message) })}
          >
            <XIcon className="size-3.5" aria-hidden />
          </Button>
        </li>
      ))}
    </ul>
  )
}
