// The browser's time zone, an IANA id such as "Asia/Bangkok" (null where it can't say).
export function browserTimeZone(): string | null {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || null
  } catch {
    return null
  }
}

// The time zones to choose from, with the one in use even if the browser doesn't list it.
export function timeZones(current?: string | null): string[] {
  let all: string[] = []
  try {
    all = Intl.supportedValuesOf('timeZone')
  } catch {
    // Older browsers: only the current one.
  }
  return current && !all.includes(current) ? [current, ...all] : all
}
