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

const GALLERY_ATTEMPTS = [
  { sharedCreator: false, repeatMoveset: false, secondVideo: false },
  { sharedCreator: true, repeatMoveset: false, secondVideo: false },
  { sharedCreator: true, repeatMoveset: true, secondVideo: false },
  { sharedCreator: true, repeatMoveset: true, secondVideo: true },
]

export function pickGalleryShown(items, count, random = Math.random) {
  const byMoveset = new Map()
  for (const item of items) {
    if (!byMoveset.has(item.movesetId)) byMoveset.set(item.movesetId, [])
    byMoveset.get(item.movesetId).push(item)
  }
  const movesets = pickRandom([...byMoveset.values()], byMoveset.size, random)

  const drawn = []
  const drawnMovesets = new Set()
  const drawnCreators = new Set()
  let hasVideo = false

  for (const pass of GALLERY_ATTEMPTS) {
    let progressed = true
    while (progressed && drawn.length < count) {
      progressed = false
      for (const group of movesets) {
        if (drawn.length >= count) break
        const { movesetId, modderIds = [] } = group[0]
        const repeat = drawnMovesets.has(movesetId)
        if (repeat && !pass.repeatMoveset) continue
        if (!repeat && !pass.sharedCreator && modderIds.some((id) => drawnCreators.has(id)))
          continue
        const open = group.filter(
          (item) =>
            !drawn.includes(item) &&
            (pass.secondVideo || !hasVideo || item.kind !== MediaKind.Video)
        )
        if (!open.length) continue
        const [item] = pickRandom(open, 1, random)
        drawn.push(item)
        drawnMovesets.add(movesetId)
        modderIds.forEach((id) => drawnCreators.add(id))
        if (item.kind === MediaKind.Video) hasVideo = true
        progressed = true
      }
    }
  }
  return drawn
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
