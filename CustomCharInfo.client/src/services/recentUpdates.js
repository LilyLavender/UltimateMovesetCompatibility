import { dateOnlyStringToLocalDate } from '@/services/dateOnly'

export const RECENTLY_UPDATED_MINIMUM = 10

function monthAfter(dateOnlyString) {
  const date = dateOnlyStringToLocalDate(dateOnlyString)
  date.setMonth(date.getMonth() + 1)
  return date
}

// Recently updated movsets:
// - most recent GB download is dated for at least a month after release
// - cannot also be in "Recent releases"
// - sortest newest -> oldest
export function recentlyUpdated(movesets, shownIds = new Set()) {
  return movesets
    .filter(
      (m) =>
        m.gameBananaUpdatedAt &&
        m.releaseDate &&
        !shownIds.has(m.movesetId) &&
        new Date(m.gameBananaUpdatedAt) >= monthAfter(m.releaseDate)
    )
    .sort((a, b) => Date.parse(b.gameBananaUpdatedAt) - Date.parse(a.gameBananaUpdatedAt))
}
