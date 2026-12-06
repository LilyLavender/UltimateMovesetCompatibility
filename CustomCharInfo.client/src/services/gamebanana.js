const API_URL = 'https://gamebanana.com/apiv11'
const MOD_PAGE_PATTERN = /^https?:\/\/(?:www\.)?gamebanana\.com\/mods\/(\d+)(?:[/?#]|$)/i

// mod id from GB mod page url
export function modIdFromUrl(url) {
  const match = MOD_PAGE_PATTERN.exec((url ?? '').trim())
  return match ? Number(match[1]) : null
}

// When mod's download last changed (newest non-archived file)
export function lastUpdateFromMod(mod) {
  const fileDates = (mod?._aFiles ?? [])
    .filter((f) => !f._bIsArchived && f._tsDateAdded)
    .map((f) => f._tsDateAdded)
  const seconds = fileDates.length
    ? Math.max(...fileDates)
    : mod?._tsDateUpdated || mod?._tsDateAdded
  return seconds ? new Date(seconds * 1000) : null
}

export async function fetchModLastUpdate(modId, fetchImpl = fetch) {
  try {
    const res = await fetchImpl(
      `${API_URL}/Mod/${modId}?_csvProperties=_tsDateAdded,_tsDateUpdated,_aFiles`
    )
    if (!res.ok) return null
    return lastUpdateFromMod(await res.json())
  } catch {
    return null
  }
}

// A mod page's screenshots as { url, thumbUrl, caption }
export function screenshotsFromMod(mod) {
  return (mod?._aPreviewMedia?._aImages ?? [])
    .filter((image) => image._sBaseUrl && image._sFile)
    .map((image) => ({
      url: `${image._sBaseUrl}/${image._sFile}`,
      thumbUrl: `${image._sBaseUrl}/${image._sFile530 ?? image._sFile220 ?? image._sFile}`,
      caption: image._sCaption ?? '',
    }))
}

export async function fetchModScreenshots(modId, fetchImpl = fetch) {
  try {
    const res = await fetchImpl(`${API_URL}/Mod/${modId}?_csvProperties=_aPreviewMedia`)
    if (!res.ok) return null
    return screenshotsFromMod(await res.json())
  } catch {
    return null
  }
}
