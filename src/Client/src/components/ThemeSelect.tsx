import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { chooseTheme, isTheme, useTheme } from '@/lib/theme'

const labels = { system: 'System', light: 'Light', dark: 'Dark' }

// The theme switch (lib/theme.ts), in the footer and in Settings. With an id, a visible <label>
// names it; without one, it names itself "Theme".
export function ThemeSelect({ id, size = 'sm' }: { id?: string; size?: 'sm' | 'default' }) {
  const theme = useTheme()
  return (
    <NativeSelect
      id={id}
      size={size}
      aria-label={id ? undefined : 'Theme'}
      value={theme}
      onChange={(event) => {
        if (isTheme(event.target.value)) chooseTheme(event.target.value)
      }}
    >
      {Object.entries(labels).map(([value, label]) => (
        <NativeSelectOption key={value} value={value}>
          {label}
        </NativeSelectOption>
      ))}
    </NativeSelect>
  )
}
