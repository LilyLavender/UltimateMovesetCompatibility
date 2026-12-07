import { describe, it, expect } from 'vitest'
import { recentlyUpdated, RECENTLY_UPDATED_MINIMUM } from '@/services/recentUpdates'

const m = (movesetId, releaseDate, gameBananaUpdatedAt) => ({
  movesetId,
  releaseDate,
  gameBananaUpdatedAt,
})

describe('recentlyUpdated', () => {
  it('keeps updates a month or more after release, newest first', () => {
    const list = recentlyUpdated([
      m(1, '2026-01-10', '2026-06-01T12:00:00Z'),
      m(2, '2026-01-10', '2026-09-01T12:00:00Z'),
      m(3, '2026-01-10', '2026-03-01T12:00:00Z'),
    ])
    expect(list.map((x) => x.movesetId)).toEqual([2, 1, 3])
  })

  it('drops an update within a month of release', () => {
    const list = recentlyUpdated([
      m(1, '2026-05-10', '2026-05-10T12:00:00Z'),
      m(2, '2026-05-10', '2026-06-08T12:00:00Z'),
      m(3, '2026-05-10', '2026-06-12T12:00:00Z'),
    ])
    expect(list.map((x) => x.movesetId)).toEqual([3])
  })

  it('drops movesets with no stored update or no release date', () => {
    const list = recentlyUpdated([
      m(1, '2026-01-10', null),
      m(2, null, '2026-09-01T12:00:00Z'),
      m(3, '2026-01-10', undefined),
    ])
    expect(list).toEqual([])
  })

  it('drops movesets already shown under Recent releases', () => {
    const list = recentlyUpdated(
      [m(1, '2026-01-10', '2026-06-01T12:00:00Z'), m(2, '2026-01-10', '2026-09-01T12:00:00Z')],
      new Set([2])
    )
    expect(list.map((x) => x.movesetId)).toEqual([1])
  })

  it('needs ten movesets before Home shows the section', () => {
    expect(RECENTLY_UPDATED_MINIMUM).toBe(10)
  })
})
