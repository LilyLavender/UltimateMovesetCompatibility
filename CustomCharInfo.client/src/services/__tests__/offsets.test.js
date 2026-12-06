import { describe, it, expect } from 'vitest'
import { formatOffset, normalizeOffset } from '@/services/offsets'

describe('normalizeOffset', () => {
  it('gives one spelling for the same value', () => {
    expect(normalizeOffset('0x01ff')).toBe('1FF')
    expect(normalizeOffset(' 1ff ')).toBe('1FF')
    expect(normalizeOffset('0')).toBe('0')
    expect(normalizeOffset('0x000')).toBe('0')
  })

  it('rejects anything that is not hex of up to 8 digits', () => {
    expect(normalizeOffset('')).toBeNull()
    expect(normalizeOffset(null)).toBeNull()
    expect(normalizeOffset('0x')).toBeNull()
    expect(normalizeOffset('xyz')).toBeNull()
    expect(normalizeOffset('123456789')).toBeNull()
  })
})

describe('formatOffset', () => {
  it('prefixes a stored offset with 0x', () => {
    expect(formatOffset('4B640')).toBe('0x4B640')
    expect(formatOffset('11D7480')).toBe('0x11D7480')
  })

  it('does not double a prefix that is already there', () => {
    expect(formatOffset('0x4B640')).toBe('0x4B640')
    expect(formatOffset('0X4B640')).toBe('0x4B640')
  })

  it('returns an empty string for nothing', () => {
    expect(formatOffset(null)).toBe('')
    expect(formatOffset(undefined)).toBe('')
    expect(formatOffset('')).toBe('')
  })
})
