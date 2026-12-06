import { describe, it, expect } from 'vitest'
import { upcomingCandidates, orderUpcoming } from '@/services/upcoming'
import { ReleaseState, RELEASE_STATE_NAMES } from '@/globals'

const TODAY = '2026-12-05'
const m = (name, extra = {}) => ({
  moddedCharName: name,
  releaseState: RELEASE_STATE_NAMES[ReleaseState.Upcoming],
  releaseDate: null,
  likeCount: 0,
  upcomingSortOrder: null,
  ...extra,
})
const names = (list) => list.map((x) => x.moddedCharName)

describe('upcomingCandidates', () => {
  it('keeps future and undated movesets and drops past, deprecated, and canceled ones', () => {
    const list = [
      m('Future', { releaseDate: '2027-01-01' }),
      m('Undated'),
      m('Today', { releaseDate: TODAY }),
      m('Past', { releaseDate: '2026-01-01' }),
      m('Deprecated', { releaseState: RELEASE_STATE_NAMES[ReleaseState.Deprecated] }),
      m('Canceled', { releaseState: RELEASE_STATE_NAMES[ReleaseState.Canceled] }),
    ]
    expect(names(upcomingCandidates(list, TODAY))).toEqual(['Future', 'Undated'])
  })
})

describe('orderUpcoming', () => {
  it('puts placed movesets first in their order, then dated, then undated', () => {
    const list = [
      m('Undated liked', { likeCount: 5 }),
      m('Later', { releaseDate: '2027-06-01' }),
      m('Second', { upcomingSortOrder: 2, releaseDate: '2027-01-01' }),
      m('Sooner', { releaseDate: '2027-02-01' }),
      m('First', { upcomingSortOrder: 1 }),
      m('Undated'),
    ]
    expect(names(orderUpcoming(list))).toEqual([
      'First',
      'Second',
      'Sooner',
      'Later',
      'Undated liked',
      'Undated',
    ])
  })

  it('keeps the unplaced order unchanged when nothing is placed', () => {
    const list = [m('B', { releaseDate: '2027-02-01' }), m('A', { releaseDate: '2027-02-01' })]
    expect(names(orderUpcoming(list))).toEqual(['A', 'B'])
  })
})
