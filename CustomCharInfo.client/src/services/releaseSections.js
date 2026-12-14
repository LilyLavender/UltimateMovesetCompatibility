import { ReleaseState, RELEASE_STATE_NAMES } from '@/globals'
import { compareDateOnlyStrings, dateOnlyStringToLocalDate } from '@/services/dateOnly'

// Orders moveset list rows (from GET /movesets, which carries the release state by name) for the release-date sort.

// Deprecated only reaches the list when the Release state filter asks for it
const RELEASED_NAMES = new Set(
  [ReleaseState.Released, ReleaseState.PendingUpdate, ReleaseState.Deprecated].map(
    (id) => RELEASE_STATE_NAMES[id]
  )
)
const OPEN_BETA = RELEASE_STATE_NAMES[ReleaseState.OpenBeta]
const CANCELED = RELEASE_STATE_NAMES[ReleaseState.Canceled]

// Public first. Public by name, private by first credited modder since their names are hidden.
export function compareByName(a, b) {
  if (!!a.privateMoveset !== !!b.privateMoveset) return a.privateMoveset ? 1 : -1
  if (!a.privateMoveset) return a.moddedCharName.localeCompare(b.moddedCharName)
  const modderA = (a.modders?.[0] || '').toLowerCase()
  const modderB = (b.modders?.[0] || '').toLowerCase()
  return modderA.localeCompare(modderB)
}

// Released: newest first, undated last.
function compareReleased(a, b) {
  if (a.releaseDate && b.releaseDate) return compareDateOnlyStrings(b.releaseDate, a.releaseDate)
  if (a.releaseDate || b.releaseDate) return a.releaseDate ? -1 : 1
  return compareByName(a, b)
}

// Unreleased: dated ones oldest first, then undated open beta, then undated upcoming (and no state).
const unreleasedRank = (m) => {
  if (m.releaseState === CANCELED) return 3
  if (m.releaseDate) return 0
  return m.releaseState === OPEN_BETA ? 1 : 2
}

function compareUnreleased(a, b) {
  const rank = unreleasedRank(a) - unreleasedRank(b)
  if (rank) return rank
  if (a.releaseDate && b.releaseDate) return compareDateOnlyStrings(a.releaseDate, b.releaseDate)
  if (a.releaseDate || b.releaseDate) return a.releaseDate ? -1 : 1
  return compareByName(a, b)
}

const LIVE_NAMES = new Set(
  [ReleaseState.Released, ReleaseState.PendingUpdate].map((id) => RELEASE_STATE_NAMES[id])
)

// Last update from GB (release date if none exist)
const lastUpdateTime = (m) => {
  if (m.gameBananaUpdatedAt) return Date.parse(m.gameBananaUpdatedAt)
  return m.releaseDate ? dateOnlyStringToLocalDate(m.releaseDate).getTime() : null
}

export function byLastUpdate(movesets) {
  return movesets
    .filter((m) => LIVE_NAMES.has(m.releaseState))
    .map((m) => ({ m, time: lastUpdateTime(m) }))
    .sort((a, b) => {
      if (a.time != null && b.time != null && a.time !== b.time) return b.time - a.time
      if ((a.time == null) !== (b.time == null)) return a.time == null ? 1 : -1
      return compareByName(a.m, b.m)
    })
    .map((x) => x.m)
}

export function releaseDateSections(movesets) {
  const released = movesets.filter((m) => RELEASED_NAMES.has(m.releaseState)).sort(compareReleased)
  const unreleased = movesets
    .filter((m) => !RELEASED_NAMES.has(m.releaseState))
    .sort(compareUnreleased)
  return { released, unreleased }
}
