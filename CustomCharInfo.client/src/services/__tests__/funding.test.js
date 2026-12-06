import { describe, it, expect } from 'vitest'
import {
  monthName,
  monthLabel,
  nextMonth,
  formatUsd,
  coveredPercent,
  monthInputToDateOnly,
  dateOnlyToMonthInput,
} from '@/services/funding'

describe('funding months', () => {
  it('names a month without going through a Date', () => {
    expect(monthName('2026-12-01')).toBe('December')
    expect(monthLabel('2027-02-01')).toBe('February 2027')
  })

  it('steps to the next month across a year end', () => {
    expect(nextMonth('2026-11-01')).toBe('2026-12-01')
    expect(nextMonth('2026-12-01')).toBe('2027-01-01')
  })

  it('reads a typed month, and refuses anything else', () => {
    expect(monthInputToDateOnly(' 2026-12 ')).toBe('2026-12-01')
    expect(monthInputToDateOnly('2026-13')).toBeNull()
    expect(monthInputToDateOnly('December')).toBeNull()
    expect(monthInputToDateOnly('')).toBeNull()
    expect(dateOnlyToMonthInput('2026-12-01')).toBe('2026-12')
    expect(dateOnlyToMonthInput(null)).toBe('')
  })
})

describe('funding amounts', () => {
  it('drops the cents of whole dollars only', () => {
    expect(formatUsd(18)).toBe('$18')
    expect(formatUsd(12.5)).toBe('$12.50')
    expect(formatUsd(null)).toBe('$0')
    expect(formatUsd(0.1 + 0.2 + 29.7)).toBe('$30')
  })

  it('keeps the covered share between 0 and 100', () => {
    expect(coveredPercent(18, 30)).toBe(60)
    expect(coveredPercent(45, 30)).toBe(100)
    expect(coveredPercent(5, 0)).toBe(0)
  })
})
