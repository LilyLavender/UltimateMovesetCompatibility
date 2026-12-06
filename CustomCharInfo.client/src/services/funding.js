const MONTH_NAMES = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
]

export const monthName = (dateOnly) => MONTH_NAMES[Number(dateOnly.slice(5, 7)) - 1] ?? ''

export const monthLabel = (dateOnly) => `${monthName(dateOnly)} ${dateOnly.slice(0, 4)}`

// The month after a date-only month
export function nextMonth(dateOnly) {
  const year = Number(dateOnly.slice(0, 4))
  const month = Number(dateOnly.slice(5, 7))
  return month === 12 ? `${year + 1}-01-01` : `${year}-${String(month + 1).padStart(2, '0')}-01`
}

// Whole dollars without cents, anything else with two decimals
export function formatUsd(amount) {
  const value = Math.round((Number(amount) || 0) * 100) / 100
  return Number.isInteger(value) ? `$${value}` : `$${value.toFixed(2)}`
}

export function coveredPercent(covered, cost) {
  if (!(cost > 0)) return 0
  return Math.max(0, Math.min(100, Math.round((covered / cost) * 100)))
}

export function monthInputToDateOnly(text) {
  const trimmed = (text ?? '').trim()
  return /^\d{4}-(0[1-9]|1[0-2])$/.test(trimmed) ? `${trimmed}-01` : null
}

export const dateOnlyToMonthInput = (dateOnly) => (dateOnly ? dateOnly.slice(0, 7) : '')
