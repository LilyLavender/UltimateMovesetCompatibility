<template>
  <section v-if="visible.length" class="panel gallery">
    <h3 class="gallery__title">
      Gallery
      <span class="gallery__count">{{ visible.length }}</span>
    </h3>

    <div ref="grid" class="gallery__grid" :style="{ '--columns': columns }">
      <figure v-for="(item, i) in shown" :key="item.url" class="gallery__item">
        <button
          type="button"
          class="gallery__tile"
          :aria-label="tileLabel(item)"
          @click="openAt(i)"
        >
          <img :src="thumbOf(item)" alt="" loading="lazy" @error="drop(item)" />
          <template v-if="item.kind === MediaKind.Video">
            <span class="gallery__play"><v-icon size="22">mdi-play</v-icon></span>
            <span class="gallery__tag">VIDEO</span>
          </template>
        </button>
        <figcaption v-if="item.description" class="gallery__caption">
          {{ item.description }}
        </figcaption>
      </figure>
    </div>

    <AppButton
      v-if="visible.length > collapsedCount && !showAll"
      variant="ghost"
      class="gallery__more"
      @click="showAll = true"
    >
      Show all {{ visible.length }}
    </AppButton>

    <!-- Viewer -->
    <v-dialog v-bind="dialogProps" v-model="viewerOpen" max-width="1100">
      <v-card
        v-if="current"
        class="viewer"
        tabindex="0"
        @keydown.left="step(-1)"
        @keydown.right="step(1)"
      >
        <div class="viewer__stage">
          <template v-if="current.kind === MediaKind.Video">
            <iframe
              v-if="playing"
              :src="youtubeEmbedUrl(youtubeId(current.url))"
              class="viewer__media"
              title="YouTube video player"
              allow="autoplay; encrypted-media; picture-in-picture; fullscreen"
              allowfullscreen
            />
            <button
              v-else
              type="button"
              class="viewer__poster"
              aria-label="Play video"
              @click="playing = true"
            >
              <img :src="thumbOf(current)" alt="" />
              <span class="gallery__play gallery__play--lg"
                ><v-icon size="34">mdi-play</v-icon></span
              >
            </button>
          </template>
          <img v-else :src="current.url" :alt="current.description ?? ''" class="viewer__image" />
        </div>

        <div class="viewer__bar">
          <AppButton
            variant="ghost"
            size="sm"
            icon="mdi-chevron-left"
            :disabled="visible.length < 2"
            @click="step(-1)"
          >
            Previous
          </AppButton>
          <span class="viewer__position">{{ index + 1 }} / {{ visible.length }}</span>
          <AppButton
            variant="ghost"
            size="sm"
            icon="mdi-chevron-right"
            :disabled="visible.length < 2"
            @click="step(1)"
          >
            Next
          </AppButton>
          <v-spacer />
          <AppButton variant="ghost" size="sm" icon="mdi-close" @click="viewerOpen = false">
            Close
          </AppButton>
        </div>
        <p v-if="current.description" class="viewer__caption">{{ current.description }}</p>
      </v-card>
    </v-dialog>
  </section>
</template>

<script setup>
import { ref, computed, watch, onMounted, onBeforeUnmount } from 'vue'
import { MediaKind } from '@/globals'
import { youtubeId, youtubeThumbUrl, youtubeEmbedUrl } from '@/services/youtube'
import { useDialogProps } from '@/composables/useDialogProps'
import AppButton from '@/components/AppButton.vue'

const props = defineProps({
  media: { type: Array, default: () => [] },
})

const dialogProps = useDialogProps()

const MIN_COLUMNS = 3
const TILE_WIDTH = 320
const GAP = 16
const grid = ref(null)
const columns = ref(MIN_COLUMNS)
let observer = null

onMounted(() => {
  if (!grid.value || typeof ResizeObserver === 'undefined') return
  observer = new ResizeObserver(([entry]) => {
    const fits = Math.floor((entry.contentRect.width + GAP) / (TILE_WIDTH + GAP))
    columns.value = Math.max(MIN_COLUMNS, fits)
  })
  observer.observe(grid.value)
})
onBeforeUnmount(() => observer?.disconnect())

const collapsedCount = computed(() => columns.value * 2)

const failed = ref(new Set())
const drop = (item) => {
  failed.value = new Set(failed.value).add(item.url)
}

const visible = computed(() => props.media.filter((item) => !failed.value.has(item.url)))
const showAll = ref(false)
const shown = computed(() =>
  showAll.value ? visible.value : visible.value.slice(0, collapsedCount.value)
)

const thumbOf = (item) =>
  item.kind === MediaKind.Video ? youtubeThumbUrl(youtubeId(item.url)) : item.url

const tileLabel = (item) => {
  const what = item.kind === MediaKind.Video ? 'Open video' : 'Open image'
  return item.description ? `${what}: ${item.description}` : what
}

const viewerOpen = ref(false)
const index = ref(0)
const playing = ref(false)
const current = computed(() => visible.value[index.value] ?? null)

const openAt = (i) => {
  index.value = i
  viewerOpen.value = true
}

const step = (by) => {
  const count = visible.value.length
  if (count < 2) return
  index.value = (index.value + by + count) % count
}

watch([index, viewerOpen], () => {
  playing.value = false
})
</script>

<style scoped>
.gallery {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.gallery__title {
  margin: 0;
  font-size: 1.25rem;
  text-transform: uppercase;
  letter-spacing: 0.01em;
}

.gallery__count {
  margin-left: 6px;
  font-family: var(--font-body);
  font-size: 13px;
  font-weight: 400;
  text-transform: none;
  color: var(--tx-3);
}

.gallery__grid {
  display: grid;
  grid-template-columns: repeat(var(--columns, 3), minmax(0, 1fr));
  gap: 16px;
}

.gallery__item {
  margin: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.gallery__tile {
  position: relative;
  display: block;
  width: 100%;
  aspect-ratio: 16 / 9;
  padding: 0;
  border: 1px solid var(--line);
  background: var(--panel-2);
  cursor: pointer;
  transition: border-color var(--dur-fast) var(--ease);
}

.gallery__tile:hover,
.gallery__tile:focus-visible {
  border-color: var(--white);
}

.gallery__tile img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.gallery__play {
  position: absolute;
  left: 50%;
  top: 50%;
  transform: translate(-50%, -50%);
  display: flex;
  align-items: center;
  justify-content: center;
  width: 56px;
  height: 40px;
  background: var(--bg);
  color: var(--white);
}

.gallery__play--lg {
  width: 84px;
  height: 60px;
}

.gallery__tag {
  position: absolute;
  left: 8px;
  bottom: 8px;
  padding: 2px 6px;
  background: var(--bg);
  color: var(--white);
  font-family: var(--font-condensed);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.06em;
}

.gallery__caption {
  font-size: 13px;
  line-height: 1.4;
  color: var(--tx-2);
  overflow-wrap: anywhere;
}

.gallery__more {
  align-self: center;
}

.viewer {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 16px;
  outline: none;
}

.viewer__stage {
  display: flex;
  align-items: center;
  justify-content: center;
  background: var(--bg);
}

.viewer__image {
  display: block;
  max-width: 100%;
  max-height: 72vh;
  object-fit: contain;
}

.viewer__media,
.viewer__poster {
  display: block;
  width: 100%;
  aspect-ratio: 16 / 9;
  max-height: 72vh;
  border: 0;
}

.viewer__poster {
  position: relative;
  padding: 0;
  background: var(--bg);
  cursor: pointer;
}

.viewer__poster img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: contain;
}

.viewer__bar {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}

.viewer__position {
  font-family: var(--font-mono);
  font-size: 13px;
  color: var(--tx-2);
}

.viewer__caption {
  margin: 0;
  font-size: 14px;
  line-height: 1.5;
  overflow-wrap: anywhere;
}

@media (max-width: 959px) {
  .gallery__grid {
    grid-template-columns: 1fr;
  }
}
</style>
