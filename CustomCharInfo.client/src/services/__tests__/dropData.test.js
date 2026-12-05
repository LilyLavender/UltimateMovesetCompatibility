import { describe, it, expect } from 'vitest'
import { droppedUrl, carriesFilesOrLink } from '@/services/dropData'

const transfer = (data) => ({
  types: Object.keys(data),
  getData: (type) => data[type] ?? '',
})

describe('droppedUrl', () => {
  it('prefers the picture itself over the page it links to', () => {
    const drop = transfer({
      'text/html':
        '<a href="https://site.example/page"><img alt="" src="https://img.example/a.png?x=1&amp;y=2"></a>',
      'text/uri-list': 'https://site.example/page',
    })
    expect(droppedUrl(drop)).toBe('https://img.example/a.png?x=1&y=2')
  })

  it('falls back to the link list, skipping comments, then to plain text', () => {
    expect(droppedUrl(transfer({ 'text/uri-list': '# note\r\nhttps://img.example/a.png' }))).toBe(
      'https://img.example/a.png'
    )
    expect(droppedUrl(transfer({ 'text/plain': ' https://img.example/b.png ' }))).toBe(
      'https://img.example/b.png'
    )
  })

  it('returns null when the drop carries no address', () => {
    expect(droppedUrl(transfer({ 'text/plain': 'just words' }))).toBeNull()
    expect(
      droppedUrl(transfer({ 'text/html': '<img src="data:image/png;base64,AAAA">' }))
    ).toBeNull()
    expect(droppedUrl(null)).toBeNull()
  })
})

describe('carriesFilesOrLink', () => {
  it('is true for files and links only', () => {
    expect(carriesFilesOrLink({ types: ['Files'] })).toBe(true)
    expect(carriesFilesOrLink({ types: ['text/uri-list', 'text/plain'] })).toBe(true)
    expect(carriesFilesOrLink({ types: ['text/plain'] })).toBe(false)
    expect(carriesFilesOrLink(null)).toBe(false)
  })
})
