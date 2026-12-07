import { useTranslation } from 'react-i18next'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { chooseTheme, isTheme, themes, useTheme } from '@/lib/theme'

// The theme switch (lib/theme.ts), in the footer and in Settings. With an id, a visible <label>
// names it; without one, it names itself "Theme".
export function ThemeSelect({ id, size = 'sm' }: { id?: string; size?: 'sm' | 'default' }) {
  const { t } = useTranslation()
  const theme = useTheme()
  return (
    <NativeSelect
      id={id}
      size={size}
      aria-label={id ? undefined : t('theme.label')}
      value={theme}
      onChange={(event) => {
        if (isTheme(event.target.value)) chooseTheme(event.target.value)
      }}
    >
      {themes.map((value) => (
        <NativeSelectOption key={value} value={value}>
          {t(`theme.${value}`)}
        </NativeSelectOption>
      ))}
    </NativeSelect>
  )
}
