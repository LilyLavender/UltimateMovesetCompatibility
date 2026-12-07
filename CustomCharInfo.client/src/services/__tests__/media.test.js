import { describe, it, expect } from 'vitest'
import {
  mediaThumbUrl,
  pickRandom,
  pickRandomSpread,
  groupMediaByMoveset,
  pickedCount,
} from '@/services/media'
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

describe('groupMediaByMoveset', () => {
  const items = [
    { movesetMediaId: 1, movesetId: 7, slottedId: 'ironman', moddedCharName: 'Iron Man' },
    { movesetMediaId: 2, movesetId: 9, slottedId: 'maya', moddedCharName: 'Maya', subtitle: 'AA' },
    { movesetMediaId: 3, movesetId: 7, slottedId: 'ironman', moddedCharName: 'Iron Man' },
  ]

  it('makes one group per moveset in first-seen order', () => {
    const groups = groupMediaByMoveset(items)
    expect(groups.map((g) => g.movesetId)).toEqual([7, 9])
    expect(groups[0].items.map((i) => i.movesetMediaId)).toEqual([1, 3])
  })

  it('names a group with its subtitle when it has one', () => {
    const groups = groupMediaByMoveset(items)
    expect(groups.map((g) => g.name)).toEqual(['Iron Man', 'Maya (AA)'])
  })

  it('returns nothing for no items', () => {
    expect(groupMediaByMoveset([])).toEqual([])
  })
})

describe('pickedCount', () => {
  it('counts only the group items in the set', () => {
    const group = { items: [{ movesetMediaId: 1 }, { movesetMediaId: 3 }] }
    expect(pickedCount(group, new Set([3, 2]))).toBe(1)
    expect(pickedCount(group, new Set())).toBe(0)
  })
})
