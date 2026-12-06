import { ReleaseState, RELEASE_STATE_NAMES } from '@/globals'
import { compareDateOnlyStrings } from '@/services/dateOnly'

// Release states that never count as upcoming
const NEVER_UPCOMING = new Set([
  RELEASE_STATE_NAMES[ReleaseState.Deprecated],
  RELEASE_STATE_NAMES[ReleaseState.Canceled],
])

const byLikesThenName = (a, b) =>
  (b.likeCount ?? 0) - (a.likeCount ?? 0) || a.moddedCharName.localeCompare(b.moddedCharName)

// Movesets that the Home page treats as upcoming
export function upcomingCandidates(movesets, todayStr) {
  return movesets.filter(
    (m) =>
      !NEVER_UPCOMING.has(m.releaseState) &&
      (!m.releaseDate || compareDateOnlyStrings(m.releaseDate, todayStr) > 0)
  )
}

// Admin-placed movesets first, then the rest
export function orderUpcoming(candidates) {
  const placed = candidates
    .filter((m) => m.upcomingSortOrder != null)
    .sort((a, b) => a.upcomingSortOrder - b.upcomingSortOrder)
  const rest = candidates.filter((m) => m.upcomingSortOrder == null)
  const dated = rest
    .filter((m) => m.releaseDate)
    .sort((a, b) => compareDateOnlyStrings(a.releaseDate, b.releaseDate) || byLikesThenName(a, b))
  const undated = rest.filter((m) => !m.releaseDate).sort(byLikesThenName)
  return [...placed, ...dated, ...undated]
}
