import { currentLocale } from './i18n'

type Value = string | number | Date

// Dates and numbers in the interface's language (lib/i18n.ts), not the browser's: someone who
// chose Thai in an English browser gets Thai dates. Call these while rendering; a component that
// uses useTranslation renders again when the language changes.
export const formatDate = (value: Value) => new Date(value).toLocaleDateString(currentLocale())
export const formatDateTime = (value: Value) => new Date(value).toLocaleString(currentLocale())
export const formatNumber = (value: number) => value.toLocaleString(currentLocale())
