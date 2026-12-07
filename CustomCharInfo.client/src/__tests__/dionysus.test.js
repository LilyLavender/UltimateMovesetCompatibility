import { describe, it, expect } from 'vitest'
import { DionysusMode, Edition } from '@/globals'
import {
  dionysusModeOptions,
  editionOptions,
  hasDionysusRelease,
  hasNonDionysusRelease,
  costumeCountText,
  dionysusSlotRange,
  dionysusSummary,
  appliesToDionysus,
  PredictEdition,
  rowsOfEdition,
  ownArticleIssue,
  OwnArticleIssue,
} from '@/services/dionysus'

describe('dionysus service', () => {
  it('lists every mode and edition as a select option', () => {
    expect(dionysusModeOptions.map((o) => o.value)).toEqual([1, 2, 3])
    expect(editionOptions.map((o) => o.value)).toEqual([0, 1, 2])
    expect([...dionysusModeOptions, ...editionOptions].every((o) => o.title)).toBe(true)
  })

  it('knows which releases a mode has', () => {
    expect(hasDionysusRelease(DionysusMode.NonDionysusOnly)).toBe(false)
    expect(hasDionysusRelease(DionysusMode.DionysusOnly)).toBe(true)
    expect(hasDionysusRelease(DionysusMode.Both)).toBe(true)
    expect(hasNonDionysusRelease(DionysusMode.DionysusOnly)).toBe(false)
    expect(hasNonDionysusRelease(DionysusMode.Both)).toBe(true)
  })

  it('treats a missing mode as non-Dionysus only', () => {
    expect(hasDionysusRelease(undefined)).toBe(false)
    expect(hasNonDionysusRelease(undefined)).toBe(true)
  })

  it('formats the costume range from c00', () => {
    expect(dionysusSlotRange(8)).toBe('c00-c07')
    expect(dionysusSlotRange(1)).toBe('c00-c00')
    expect(dionysusSlotRange(null)).toBe('c00-c07')
  })

  it('summarizes a moveset for the table', () => {
    expect(dionysusSummary(DionysusMode.NonDionysusOnly)).toBe('No')
    expect(dionysusSummary(DionysusMode.DionysusOnly)).toBe('Required')
    expect(dionysusSummary(DionysusMode.Both)).toBe('Optional')
  })

  it('counts costumes from the slot range, the Dionysus count, or both', () => {
    expect(costumeCountText(DionysusMode.NonDionysusOnly, 'c08-c15', null)).toBe('8')
    expect(costumeCountText(DionysusMode.DionysusOnly, null, 12)).toBe('12')
    expect(costumeCountText(DionysusMode.Both, 'c128-c135', 8)).toBe('8')
    expect(costumeCountText(DionysusMode.Both, 'c128-c135', 16)).toBe('8 / 16')
    expect(costumeCountText(undefined, 'c???', null)).toBe('')
  })

  it('applies a row to the Dionysus release unless it is non-Dionysus only', () => {
    expect(appliesToDionysus(Edition.Both)).toBe(true)
    expect(appliesToDionysus(Edition.DionysusOnly)).toBe(true)
    expect(appliesToDionysus(Edition.NonDionysusOnly)).toBe(false)
  })

  it('lets only a Dionysus release clone the moveset own articles', () => {
    expect(ownArticleIssue(DionysusMode.NonDionysusOnly, Edition.Both)).toBe(
      OwnArticleIssue.NotAllowed
    )
    expect(ownArticleIssue(undefined, Edition.DionysusOnly)).toBe(OwnArticleIssue.NotAllowed)
    expect(ownArticleIssue(DionysusMode.DionysusOnly, Edition.Both)).toBeNull()
    expect(ownArticleIssue(DionysusMode.Both, Edition.DionysusOnly)).toBeNull()
    expect(ownArticleIssue(DionysusMode.Both, Edition.Both)).toBe(OwnArticleIssue.NeedsDionysusOnly)
    expect(ownArticleIssue(DionysusMode.Both, Edition.NonDionysusOnly)).toBe(
      OwnArticleIssue.NeedsDionysusOnly
    )
  })

  it('keeps the rows a release has', () => {
    const rows = [
      { id: 1, edition: Edition.Both },
      { id: 2, edition: Edition.NonDionysusOnly },
      { id: 3, edition: Edition.DionysusOnly },
      { id: 4 },
    ]
    expect(rowsOfEdition(rows, PredictEdition.Dionysus).map((r) => r.id)).toEqual([1, 3, 4])
    expect(rowsOfEdition(rows, PredictEdition.NonDionysus).map((r) => r.id)).toEqual([1, 2, 4])
    expect(rowsOfEdition(null, PredictEdition.Dionysus)).toEqual([])
  })
})
