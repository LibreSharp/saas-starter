import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'

export function NotFound() {
  const { t } = useTranslation()
  return (
    <div className="mx-auto max-w-3xl px-6 py-16">
      <h1 className="mb-2 text-2xl font-semibold">{t('common.pageNotFound')}</h1>
      <Button asChild variant="link" className="px-0">
        <Link to="/">{t('common.goHome')}</Link>
      </Button>
    </div>
  )
}
