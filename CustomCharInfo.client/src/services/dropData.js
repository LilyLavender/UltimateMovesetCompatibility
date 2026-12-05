const HTTP_URL = /^https?:\/\/\S+$/i

// Address of an image or link dropped from the browser
export function droppedUrl(dataTransfer) {
  if (!dataTransfer) return null

  const html = dataTransfer.getData('text/html')
  const src = html && /<img[^>]+src\s*=\s*["']([^"']+)["']/i.exec(html)?.[1]
  if (src && HTTP_URL.test(src)) return src.replace(/&amp;/g, '&')

  const candidates = [
    ...dataTransfer
      .getData('text/uri-list')
      .split(/\r?\n/)
      .filter((line) => line && !line.startsWith('#')),
    dataTransfer.getData('text/plain').trim(),
  ]
  return candidates.find((value) => HTTP_URL.test(value)) ?? null
}

export function carriesFilesOrLink(dataTransfer) {
  const types = Array.from(dataTransfer?.types ?? [])
  return types.includes('Files') || types.includes('text/uri-list')
}
