import { describe, it, expect } from 'vitest'
import {
  mediaThumbUrl,
  pickRandom,
  pickGalleryShown,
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

describe('pickGalleryShown', () => {
  const RUNS = 200
  const image = (id, movesetId, modderIds = []) => ({
    id,
    movesetId,
    modderIds,
    kind: MediaKind.Image,
  })
  const video = (id, movesetId, modderIds = []) => ({
    id,
    movesetId,
    modderIds,
    kind: MediaKind.Video,
  })
  const movesetsOf = (drawn) => new Set(drawn.map((i) => i.movesetId))
  const videosIn = (drawn) => drawn.filter((i) => i.kind === MediaKind.Video).length

  it('never repeats a moveset while enough movesets have picks', () => {
    const items = [image(1, 'a'), image(2, 'a'), image(3, 'a'), image(4, 'b'), image(5, 'c')]

    for (let run = 0; run < RUNS; run++) {
      expect(movesetsOf(pickGalleryShown(items, 3)).size).toBe(3)
    }
  })

  it('gives every moveset the same chance whatever its pick count', () => {
    const items = [1, 2, 3, 4, 5].map((id) => image(id, 'big'))
    for (const name of ['b', 'c', 'd', 'e', 'f']) items.push(image(name, name))
    const runs = 3000
    let bigShown = 0

    for (let run = 0; run < runs; run++) {
      if (movesetsOf(pickGalleryShown(items, 3)).has('big')) bigShown++
    }

    expect(bigShown / runs).toBeGreaterThan(0.42)
    expect(bigShown / runs).toBeLessThan(0.58)
  })

  it('shows one video at most while images can fill the places', () => {
    const items = [
      video(1, 'a'),
      video(2, 'b'),
      image(3, 'b'),
      video(4, 'c'),
      image(5, 'd'),
      image(6, 'e'),
    ]

    for (let run = 0; run < RUNS; run++) {
      const drawn = pickGalleryShown(items, 3)
      expect(drawn).toHaveLength(3)
      expect(movesetsOf(drawn).size).toBe(3)
      expect(videosIn(drawn)).toBeLessThanOrEqual(1)
    }
  })

  it('keeps movesets by one creator apart while enough creators have picks', () => {
    const items = [
      image(1, 'a', [1]),
      image(2, 'b', [1, 2]),
      image(3, 'c', [3]),
      image(4, 'd', [4]),
      image(5, 'e', [2]),
    ]

    for (let run = 0; run < RUNS; run++) {
      const creators = pickGalleryShown(items, 3).flatMap((i) => i.modderIds)
      expect(new Set(creators).size).toBe(creators.length)
    }
  })

  it('repeats a creator before it repeats a moveset', () => {
    const items = [image(1, 'a', [1]), image(2, 'a', [1]), image(3, 'b', [1]), image(4, 'c', [2])]

    for (let run = 0; run < RUNS; run++) {
      expect(movesetsOf(pickGalleryShown(items, 3)).size).toBe(3)
    }
  })

  it('repeats a moveset before it shows a second video', () => {
    const items = [image(1, 'a'), image(2, 'a'), video(3, 'b'), video(4, 'c')]

    for (let run = 0; run < RUNS; run++) {
      const drawn = pickGalleryShown(items, 3)
      expect(drawn).toHaveLength(3)
      expect(videosIn(drawn)).toBe(1)
    }
  })

  it('shows a second video only when nothing else is left', () => {
    const items = [video(1, 'a'), video(2, 'b'), image(3, 'c')]

    const drawn = pickGalleryShown(items, 3)

    expect(drawn).toHaveLength(3)
    expect(videosIn(drawn)).toBe(2)
  })

  it('treats a pick without modder ids as having no creator', () => {
    const items = [
      { id: 1, movesetId: 'a' },
      { id: 2, movesetId: 'b' },
      { id: 3, movesetId: 'c' },
    ]

    expect(pickGalleryShown(items, 3)).toHaveLength(3)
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
