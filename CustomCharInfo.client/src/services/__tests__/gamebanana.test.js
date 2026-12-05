import { describe, it, expect, vi } from 'vitest'
import { modIdFromUrl, lastUpdateFromMod, fetchModLastUpdate } from '@/services/gamebanana'

const at = (seconds) => new Date(seconds * 1000)

describe('modIdFromUrl', () => {
  it('reads the id from a mod page link', () => {
    expect(modIdFromUrl('https://gamebanana.com/mods/12345')).toBe(12345)
    expect(modIdFromUrl(' http://www.gamebanana.com/mods/12345?tab=files ')).toBe(12345)
    expect(modIdFromUrl('https://gamebanana.com/mods/12345/')).toBe(12345)
  })

  it('returns null for anything else', () => {
    expect(modIdFromUrl('https://gamebanana.com/wips/12345')).toBeNull()
    expect(modIdFromUrl('https://gamebanana.com/mods/cats/3330')).toBeNull()
    expect(modIdFromUrl('https://github.com/a/b')).toBeNull()
    expect(modIdFromUrl('')).toBeNull()
    expect(modIdFromUrl(null)).toBeNull()
  })
})

describe('lastUpdateFromMod', () => {
  it('takes the newest file that is not archived', () => {
    const mod = {
      _tsDateUpdated: 900,
      _tsDateAdded: 100,
      _aFiles: [
        { _tsDateAdded: 300, _bIsArchived: false },
        { _tsDateAdded: 500, _bIsArchived: false },
        { _tsDateAdded: 800, _bIsArchived: true },
      ],
    }
    expect(lastUpdateFromMod(mod)).toEqual(at(500))
  })

  it('falls back to the updated date, then the added date', () => {
    const archivedOnly = [{ _tsDateAdded: 800, _bIsArchived: true }]
    expect(
      lastUpdateFromMod({ _tsDateUpdated: 900, _tsDateAdded: 100, _aFiles: archivedOnly })
    ).toEqual(at(900))
    expect(lastUpdateFromMod({ _tsDateUpdated: 0, _tsDateAdded: 100 })).toEqual(at(100))
    expect(lastUpdateFromMod({})).toBeNull()
  })
})

describe('fetchModLastUpdate', () => {
  it('asks for the mod and returns its date', async () => {
    const fetchImpl = vi.fn(async () => ({
      ok: true,
      json: async () => ({ _aFiles: [{ _tsDateAdded: 500, _bIsArchived: false }] }),
    }))

    expect(await fetchModLastUpdate(42, fetchImpl)).toEqual(at(500))
    expect(fetchImpl.mock.calls[0][0]).toContain('/Mod/42?')
  })

  it('returns null on a failed response or a network error', async () => {
    expect(await fetchModLastUpdate(42, async () => ({ ok: false }))).toBeNull()
    expect(
      await fetchModLastUpdate(42, async () => {
        throw new Error('offline')
      })
    ).toBeNull()
  })
})
