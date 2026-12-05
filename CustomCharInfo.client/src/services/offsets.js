// Hook addresses are stored without a prefix (see OffsetFormat on the server) and always shown with 0x.

export function formatOffset(offset) {
  if (offset === null || offset === undefined || offset === '') return ''
  return `0x${String(offset).replace(/^0x/i, '')}`
}

export function normalizeOffset(input) {
  let text = String(input ?? '').trim()
  if (/^0x/i.test(text)) text = text.slice(2)
  if (!/^[0-9a-f]+$/i.test(text)) return null
  text = text.replace(/^0+/, '') || '0'
  return text.length > 8 ? null : text.toUpperCase()
}
