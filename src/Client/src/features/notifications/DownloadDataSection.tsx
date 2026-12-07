import { useMutation } from '@tanstack/react-query'
import { Button } from '@/components/ui/button'
import { ErrorText } from '../../components/Messages'
import { Section } from '../../components/Section'
import { downloadFile } from '../../lib/download'
import { useTranslation } from 'react-i18next'

// Settings: "Download your data", everything the app stores about the user as a JSON file.
export function DownloadDataSection() {
  const { t } = useTranslation()
  const download = useMutation({ mutationFn: () => downloadFile('/api/account/export', 'my-data.json') })
  return (
    <Section title={t('notifications.dataTitle')} description={t('notifications.dataDescription')}>
      <ErrorText error={download.error} className="mb-3" />
      <Button variant="outline" disabled={download.isPending} onClick={() => download.mutate()}>
        {t('notifications.dataDownload')}
      </Button>
    </Section>
  )
}
