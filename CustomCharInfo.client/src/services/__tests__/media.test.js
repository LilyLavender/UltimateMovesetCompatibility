import { describe, it, expect } from 'vitest'
import { mediaThumbUrl, pickRandom, pickRandomSpread } from '@/services/media'
import { MediaKind } from '@/globals'

describe('mediaThumbUrl', () => {
  it('is the image itself, or the thumbnail of a video', () => {
    expect(mediaThumbUrl({ kind: MediaKind.Image, url: 'https://img.example/a.png' })).toBe(
      'https://img.example/a.png'
    )
    expect(
      mediaThumbUrl({ kind: MediaKind.Video, url: 'https://www.youtube.com/watch?v=dQw4w9WgXcQ' })
    ).toBe('https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg')
  })
})

describe('pickRandom', () => {
  it('draws distinct items and leaves the source alone', () => {
    const items = [1, 2, 3, 4, 5]
    const drawn = pickRandom(items, 3)

    expect(drawn).toHaveLength(3)
    expect(new Set(drawn).size).toBe(3)
    expect(items).toEqual([1, 2, 3, 4, 5])
  })

  it('follows the random source', () => {
    expect(pickRandom(['a', 'b', 'c'], 2, () => 0)).toEqual(['a', 'b'])
    expect(pickRandom(['a', 'b', 'c'], 2, () => 0.99)).toEqual(['c', 'b'])
  })

  it('returns everything when asked for more than there is', () => {
    expect(pickRandom([1, 2], 5)).toHaveLength(2)
  })
})

describe('pickRandomSpread', () => {
  const item = (id, movesetId) => ({ id, movesetId })
  const byMoveset = (i) => i.movesetId

  it('never repeats a moveset while enough movesets have picks', () => {
    const items = [item(1, 'a'), item(2, 'a'), item(3, 'a'), item(4, 'b'), item(5, 'c')]

    for (let run = 0; run < 50; run++) {
      const drawn = pickRandomSpread(items, 3, byMoveset)
      expect(new Set(drawn.map(byMoveset)).size).toBe(3)
    }
  })

  it('fills the remaining places with repeats when movesets run out', () => {
    const items = [item(1, 'a'), item(2, 'a'), item(3, 'a'), item(4, 'b')]

    const drawn = pickRandomSpread(items, 3, byMoveset)

    expect(drawn).toHaveLength(3)
    expect(new Set(drawn.map((i) => i.id)).size).toBe(3)
    expect(new Set(drawn.map(byMoveset)).size).toBe(2)
  })
})
