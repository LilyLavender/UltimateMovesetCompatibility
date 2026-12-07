import { DionysusMode, DIONYSUS_MODE_NAMES, Edition, EDITION_NAMES } from '@/globals'
import { formatSlotRange } from '@/services/slots'

export const DEFAULT_DIONYSUS_SLOT_COUNT = 8
export const MAX_DIONYSUS_SLOT_COUNT = 256

const toOptions = (values, names) => values.map((value) => ({ title: names[value], value }))

export const dionysusModeOptions = toOptions(
  [DionysusMode.NonDionysusOnly, DionysusMode.DionysusOnly, DionysusMode.Both],
  DIONYSUS_MODE_NAMES
)

export const editionOptions = toOptions(
  [Edition.Both, Edition.NonDionysusOnly, Edition.DionysusOnly],
  EDITION_NAMES
)

export const hasDionysusRelease = (mode) =>
  mode === DionysusMode.DionysusOnly || mode === DionysusMode.Both

export const hasNonDionysusRelease = (mode) => mode !== DionysusMode.DionysusOnly

// Costume range of Dionysus release (starts at c00)
export const dionysusSlotRange = (count) =>
  formatSlotRange(0, (Number(count) || DEFAULT_DIONYSUS_SLOT_COUNT) - 1)

// Whether a moveset needs Dionysus
export const dionysusSummary = (mode) => {
  if (!hasDionysusRelease(mode)) return 'No'
  return mode === DionysusMode.DionysusOnly ? 'Required' : 'Optional'
}

// Costume count for the moveset table
export const costumeCountText = (mode, slotsRange, dionysusCount) => {
  const match = /^c(\d+)-c(\d+)$/.exec(slotsRange ?? '')
  const slotted = match ? Number(match[2]) - Number(match[1]) + 1 : null
  const dionysus = hasDionysusRelease(mode)
    ? Number(dionysusCount) || DEFAULT_DIONYSUS_SLOT_COUNT
    : null
  if (!hasNonDionysusRelease(mode) || slotted == null)
    return dionysus == null ? '' : String(dionysus)
  return dionysus == null || dionysus === slotted ? String(slotted) : `${slotted} / ${dionysus}`
}

// Whether a hook or article row applies to the Dionysus release of its moveset
export const appliesToDionysus = (edition) => edition !== Edition.NonDionysusOnly

export const OwnArticleIssue = Object.freeze({
  NotAllowed: 'not-allowed',
  NeedsDionysusOnly: 'needs-dionysus-only',
})

export const ownArticleIssue = (mode, edition) => {
  if (!hasDionysusRelease(mode)) return OwnArticleIssue.NotAllowed
  if (mode === DionysusMode.Both && edition !== Edition.DionysusOnly)
    return OwnArticleIssue.NeedsDionysusOnly
  return null
}

export const PredictEdition = Object.freeze({ Dionysus: 'dionysus', NonDionysus: 'non-dionysus' })

export const rowsOfEdition = (rows, predictEdition) =>
  (rows ?? []).filter((row) =>
    predictEdition === PredictEdition.Dionysus
      ? row.edition !== Edition.NonDionysusOnly
      : row.edition !== Edition.DionysusOnly
  )
