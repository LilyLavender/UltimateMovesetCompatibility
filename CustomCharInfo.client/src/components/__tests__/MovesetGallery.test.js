import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import { createVuetify } from 'vuetify'
import MovesetGallery from '@/components/MovesetGallery.vue'
import { MediaKind } from '@/globals'

const vuetify = createVuetify()

const image = (n) => ({
  movesetMediaId: n,
  kind: MediaKind.Image,
  url: `https://img.example/${n}.png`,
  description: `Shot ${n}`,
})
const video = {
  movesetMediaId: 99,
  kind: MediaKind.Video,
  url: 'https://www.youtube.com/watch?v=dQw4w9WgXcQ',
  description: 'Showcase',
}

const mountGallery = (media) =>
  mount(MovesetGallery, {
    props: { media },
    global: { plugins: [vuetify], stubs: { VDialog: true } },
  })

describe('MovesetGallery', () => {
  it('renders nothing for an empty gallery', () => {
    expect(mountGallery([]).find('.gallery').exists()).toBe(false)
  })

  it('shows two rows until asked for the rest', async () => {
    const wrapper = mountGallery([1, 2, 3, 4, 5, 6, 7, 8].map(image))

    expect(wrapper.findAll('.gallery__item')).toHaveLength(6)
    const more = wrapper.find('.gallery__more')
    expect(more.text()).toContain('Show all 8')

    await more.trigger('click')

    expect(wrapper.findAll('.gallery__item')).toHaveLength(8)
    expect(wrapper.find('.gallery__more').exists()).toBe(false)
  })

  it('shows a video through its thumbnail, never the player', () => {
    const wrapper = mountGallery([video])

    expect(wrapper.find('.gallery__tile img').attributes('src')).toBe(
      'https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg'
    )
    expect(wrapper.find('.gallery__tag').text()).toBe('VIDEO')
    expect(wrapper.find('iframe').exists()).toBe(false)
  })

  it('drops an image that fails to load', async () => {
    const wrapper = mountGallery([image(1), image(2)])

    await wrapper.find('.gallery__tile img').trigger('error')

    expect(wrapper.findAll('.gallery__item')).toHaveLength(1)
    expect(wrapper.find('.gallery__count').text()).toBe('1')
  })
})
