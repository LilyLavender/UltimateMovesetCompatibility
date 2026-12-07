import { MediaKind } from '@/globals'
import { youtubeId, youtubeThumbUrl } from '@/services/youtube'

export function mediaThumbUrl(item) {
  return item.kind === MediaKind.Video ? youtubeThumbUrl(youtubeId(item.url)) : item.url
}

export function pickRandom(items, count, random = Math.random) {
  const pool = [...items]
  const drawn = []
  while (drawn.length < count && pool.length) {
    drawn.push(pool.splice(Math.floor(random() * pool.length), 1)[0])
  }
  return drawn
}

export function pickRandomSpread(items, count, keyOf, random = Math.random) {
  const shuffled = pickRandom(items, items.length, random)
  const seen = new Set()
  const firsts = []
  const repeats = []
  for (const item of shuffled) {
    const key = keyOf(item)
    if (seen.has(key)) repeats.push(item)
    else {
      seen.add(key)
      firsts.push(item)
    }
  }
  return [...firsts, ...repeats].slice(0, count)
}

// Group gallery items by moveset in the order movesets appear
export function groupMediaByMoveset(items) {
  const groups = new Map()
  for (const item of items) {
    if (!groups.has(item.movesetId)) {
      groups.set(item.movesetId, {
        movesetId: item.movesetId,
        slottedId: item.slottedId,
        name: item.subtitle ? `${item.moddedCharName} (${item.subtitle})` : item.moddedCharName,
        items: [],
      })
    }
    groups.get(item.movesetId).items.push(item)
  }
  return [...groups.values()]
}

export function pickedCount(group, pickedIds) {
  return group.items.filter((item) => pickedIds.has(item.movesetMediaId)).length
}
