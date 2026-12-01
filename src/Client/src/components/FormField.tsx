import type { ReactNode } from 'react'

// A form field with its label above it, always visible (a placeholder disappears as soon as
// someone types). The control goes inside, so the label names it.
export function FormField({ label, children }: { label: ReactNode; children: ReactNode }) {
  return (
    <label className="grid gap-1.5 text-sm">
      <span className="font-medium">{label}</span>
      {children}
    </label>
  )
}
