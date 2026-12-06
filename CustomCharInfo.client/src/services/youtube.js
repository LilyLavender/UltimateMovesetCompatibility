const ID = /^[A-Za-z0-9_-]{11}$/

export function youtubeId(input) {
  let url
  try {
    url = new URL(String(input ?? '').trim())
  } catch {
    return null
  }
  if (url.protocol !== 'https:' && url.protocol !== 'http:') return null

  const host = url.hostname.toLowerCase().replace(/^(www|m)\./, '')
  let id = null
  if (host === 'youtu.be') id = url.pathname.replace(/^\/+|\/+$/g, '')
  else if (host === 'youtube.com' && url.pathname === '/watch') id = url.searchParams.get('v')
  else if (host === 'youtube.com' && url.pathname.startsWith('/shorts/'))
    id = url.pathname.slice('/shorts/'.length).replace(/\/+$/, '')

  return id && ID.test(id) ? id : null
}

export const youtubeWatchUrl = (id) => `https://www.youtube.com/watch?v=${id}`
export const youtubeThumbUrl = (id) => `https://i.ytimg.com/vi/${id}/hqdefault.jpg`
export const youtubeEmbedUrl = (id) => `https://www.youtube-nocookie.com/embed/${id}?autoplay=1`
