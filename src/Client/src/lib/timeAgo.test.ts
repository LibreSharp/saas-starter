import { describe, expect, it } from 'vitest'
import { timeAgo } from './timeAgo'

describe('timeAgo', () => {
  const now = new Date('2026-12-01T12:00:00Z').getTime()

  it('says "just now" under a minute', () => {
    expect(timeAgo('2026-12-01T11:59:30Z', now)).toBe('just now')
  })

  it('uses the largest whole unit', () => {
    expect(timeAgo('2026-12-01T11:55:00Z', now)).toMatch(/5 minutes ago/)
    expect(timeAgo('2026-12-01T09:00:00Z', now)).toMatch(/3 hours ago/)
    expect(timeAgo('2026-11-30T12:00:00Z', now)).toMatch(/yesterday|1 day ago/)
  })
})
