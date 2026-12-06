import { describe, it, expect } from 'vitest'
import { youtubeId, youtubeWatchUrl, youtubeThumbUrl, youtubeEmbedUrl } from '@/services/youtube'

describe('youtubeId', () => {
  it.each([
    'https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=42s',
    'https://youtu.be/dQw4w9WgXcQ?si=abc',
    'https://youtube.com/shorts/dQw4w9WgXcQ',
    'http://m.youtube.com/watch?v=dQw4w9WgXcQ',
    '  https://youtu.be/dQw4w9WgXcQ  ',
  ])('reads the id from %s', (url) => {
    expect(youtubeId(url)).toBe('dQw4w9WgXcQ')
  })

  it.each([
    'https://vimeo.com/123456',
    'https://www.youtube.com/watch?v=short',
    'https://www.youtube.com/channel/abc',
    'https://notyoutube.com/watch?v=dQw4w9WgXcQ',
    'not a link',
    '',
    null,
  ])('rejects %s', (url) => {
    expect(youtubeId(url)).toBeNull()
  })
})

describe('youtube addresses', () => {
  it('builds the stored link, the thumbnail, and the cookie-free player', () => {
    expect(youtubeWatchUrl('dQw4w9WgXcQ')).toBe('https://www.youtube.com/watch?v=dQw4w9WgXcQ')
    expect(youtubeThumbUrl('dQw4w9WgXcQ')).toBe('https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg')
    expect(youtubeEmbedUrl('dQw4w9WgXcQ')).toContain(
      'https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ'
    )
  })
})
