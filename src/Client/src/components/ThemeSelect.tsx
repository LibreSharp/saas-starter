import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { chooseTheme, isTheme, useTheme } from '@/lib/theme'

const labels = { system: 'System', light: 'Light', dark: 'Dark' }

// The footer's theme switch (lib/theme.ts).
export function ThemeSelect() {
  const theme = useTheme()
  return (
    <NativeSelect
      size="sm"
      aria-label="Theme"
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
