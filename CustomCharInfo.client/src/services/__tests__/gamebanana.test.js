import { describe, it, expect, vi } from 'vitest'
import {
  modIdFromUrl,
  lastUpdateFromMod,
  fetchModLastUpdate,
  screenshotsFromMod,
  fetchModScreenshots,
} from '@/services/gamebanana'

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

describe('screenshotsFromMod', () => {
  const base = 'https://images.gamebanana.com/img/ss/mods'

  it('builds the full image, the thumbnail, and the caption', () => {
    const mod = {
      _aPreviewMedia: {
        _aImages: [
          { _sBaseUrl: base, _sFile: 'a.jpg', _sFile530: '530-90_a.jpg', _sCaption: 'Side B' },
          { _sBaseUrl: base, _sFile: 'b.jpg', _sFile220: '220-90_b.jpg' },
          { _sBaseUrl: base, _sFile: 'c.jpg' },
        ],
      },
    }
    expect(screenshotsFromMod(mod)).toEqual([
      { url: `${base}/a.jpg`, thumbUrl: `${base}/530-90_a.jpg`, caption: 'Side B' },
      { url: `${base}/b.jpg`, thumbUrl: `${base}/220-90_b.jpg`, caption: '' },
      { url: `${base}/c.jpg`, thumbUrl: `${base}/c.jpg`, caption: '' },
    ])
  })

  it('is empty for a mod with no preview media', () => {
    expect(screenshotsFromMod({ _aPreviewMedia: null })).toEqual([])
    expect(screenshotsFromMod(null)).toEqual([])
  })
})

describe('fetchModScreenshots', () => {
  it('asks for the preview media of the mod', async () => {
    const fetchImpl = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({
        _aPreviewMedia: { _aImages: [{ _sBaseUrl: 'https://i.example', _sFile: 'a.jpg' }] },
      }),
    })

    const shots = await fetchModScreenshots(42, fetchImpl)

    expect(fetchImpl.mock.calls[0][0]).toContain('/Mod/42?_csvProperties=_aPreviewMedia')
    expect(shots).toHaveLength(1)
  })

  it('returns null when the mod cannot be read', async () => {
    expect(await fetchModScreenshots(42, vi.fn().mockResolvedValue({ ok: false }))).toBeNull()
    expect(
      await fetchModScreenshots(42, vi.fn().mockRejectedValue(new Error('offline')))
    ).toBeNull()
  })
})
