import { useTranslation } from 'react-i18next'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { chooseLanguage, languageNames, languages } from '@/lib/i18n'

// The language switch (lib/i18n.ts), in the footer and in Settings. Hidden while the app has
// only one language. With an id, a visible <label> names it; without one, it names itself.
export function LanguageSelect({ id, size = 'sm' }: { id?: string; size?: 'sm' | 'default' }) {
  const { t, i18n } = useTranslation()
  if (languages.length < 2) return null
  return (
    <NativeSelect
      id={id}
      size={size}
      aria-label={id ? undefined : t('language.label')}
      value={i18n.resolvedLanguage}
      onChange={(event) => void chooseLanguage(event.target.value)}
    >
      {languages.map((language) => (
        <NativeSelectOption key={language} value={language} lang={language}>
          {languageNames[language] ?? language}
        </NativeSelectOption>
      ))}
    </NativeSelect>
  )
}
