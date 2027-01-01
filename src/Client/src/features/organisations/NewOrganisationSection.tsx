import { Link } from 'react-router'
import { PlusIcon } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { Button } from '@/components/ui/button'
import { Section } from '../../components/Section'

// Settings → Preferences: starting another organisation. The switcher at the top of the sidebar
// only shows once there's more than one, so this is where the second one comes from.
export function NewOrganisationSection() {
  const { t } = useTranslation()
  return (
    <Section title={t('organisation.newTitle')} description={t('organisation.newDescription')}>
      <Button asChild variant="outline">
        <Link to="/organisation/new">
          <PlusIcon aria-hidden="true" />
          {t('organisation.newTitle')}
        </Link>
      </Button>
    </Section>
  )
}
