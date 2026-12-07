import { describe, it, expect } from 'vitest'
import { HookMethod } from '@/globals'
import {
  hookName,
  hookTitle,
  hookMethods,
  hookMethodOptions,
  defaultHookMethod,
  compareHooks,
  vtableName,
} from '@/services/hooks'

const vtable = { kind: 'mario', slotName: 'OnFrame5' }
const offsetOnly = { offset: 'AF9350', description: 'On attack' }
const slotOnly = { offset: null, vtable, description: 'Mario frame' }
const both = { offset: 'B00000', vtable, description: 'Mario frame, patched' }

describe('hookName', () => {
  it('uses the address when there is one', () => {
    expect(hookName(offsetOnly)).toBe('0xAF9350')
    expect(hookName(both)).toBe('0xB00000')
  })

  it('falls back to kind and slot', () => {
    expect(hookName(slotOnly)).toBe('mario OnFrame5')
  })

  it('names a Smashline use by kind and slot even when an address exists', () => {
    expect(hookName(both, HookMethod.SmashlineKind)).toBe('mario OnFrame5')
    expect(hookName(both, HookMethod.SmashlineCostume)).toBe('mario OnFrame5')
    expect(hookName(offsetOnly, HookMethod.SmashlineKind)).toBe('0xAF9350')
  })

  it('reads a flat predictor row', () => {
    expect(hookName({ offset: null, kind: 'mario_fireball', slotName: 'OnSearch' })).toBe(
      'mario_fireball OnSearch'
    )
  })

  it('is empty for nothing', () => {
    expect(hookName(null)).toBe('')
    expect(vtableName(null)).toBe('')
  })
})

describe('hookTitle', () => {
  it('adds the description', () => {
    expect(hookTitle(slotOnly)).toBe('mario OnFrame5 (Mario frame)')
  })
})

describe('hook methods', () => {
  it('offers a patch only with an address and Smashline only with an identity', () => {
    expect(hookMethods(offsetOnly)).toEqual([HookMethod.OffsetPatch])
    expect(hookMethods(slotOnly)).toEqual([HookMethod.SmashlineKind, HookMethod.SmashlineCostume])
    expect(hookMethods(both)).toEqual([
      HookMethod.OffsetPatch,
      HookMethod.SmashlineKind,
      HookMethod.SmashlineCostume,
    ])
  })

  it('defaults to the first one offered', () => {
    expect(defaultHookMethod(offsetOnly)).toBe(HookMethod.OffsetPatch)
    expect(defaultHookMethod(slotOnly)).toBe(HookMethod.SmashlineKind)
    expect(defaultHookMethod(both)).toBe(HookMethod.OffsetPatch)
    expect(defaultHookMethod(undefined)).toBe(HookMethod.OffsetPatch)
  })

  it('builds select options', () => {
    expect(hookMethodOptions(offsetOnly)).toEqual([
      { title: 'Offset patch', value: HookMethod.OffsetPatch },
    ])
  })
})

describe('compareHooks', () => {
  it('sorts addresses by value and puts hooks without one last, by name', () => {
    const luigi = { offset: null, vtable: { kind: 'luigi', slotName: 'OnAttack' } }
    const small = { offset: 'FF' }
    const sorted = [slotOnly, offsetOnly, luigi, small].sort(compareHooks)
    expect(sorted).toEqual([small, offsetOnly, luigi, slotOnly])
  })
})
