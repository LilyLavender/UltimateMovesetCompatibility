<template>
  <div class="gallery-editor">
    <div class="gallery-editor__head">
      <span class="gallery-editor__count">{{ items.length }} of {{ GALLERY_LIMITS.maxItems }}</span>
      <span class="gallery-editor__add">
        <AppButton
          variant="ghost"
          size="sm"
          :icon="adding === MediaKind.Image ? 'mdi-close' : 'mdi-image-plus'"
          :disabled="isFull && !adding"
          @click="toggleAdd(MediaKind.Image)"
        >
          {{ adding === MediaKind.Image ? 'Cancel' : 'Add images' }}
        </AppButton>
        <AppButton
          variant="ghost"
          size="sm"
          :icon="adding === MediaKind.Video ? 'mdi-close' : 'mdi-video-plus'"
          :disabled="isFull && !adding"
          @click="toggleAdd(MediaKind.Video)"
        >
          {{ adding === MediaKind.Video ? 'Cancel' : 'Add videos' }}
        </AppButton>
        <AppButton
          variant="ghost"
          size="sm"
          icon="mdi-image-multiple"
          :disabled="!gameBananaModId || isFull"
          :title="
            gameBananaModId ? '' : 'Set a GameBanana mod page link on this moveset to use this.'
          "
          @click="pickerOpen = true"
        >
          Pull from GameBanana
        </AppButton>
      </span>
    </div>

    <!-- Add -->
    <v-expand-transition>
      <div v-if="adding === MediaKind.Image" class="gallery-editor__form">
        <div
          class="dropzone"
          :class="{ 'dropzone--dragging': isDragging }"
          role="button"
          tabindex="0"
          @click="pickFiles"
          @keydown.enter="pickFiles"
          @dragover.prevent="isDragging = true"
          @dragleave.prevent="isDragging = false"
          @drop.prevent.stop="onZoneDrop"
        >
          <v-icon size="26">mdi-tray-arrow-up</v-icon>
          Click or drop images here
          <span class="dropzone__hint">
            Any shape, up to {{ maxMegabytes }} MB each. Several at once is fine.
          </span>
        </div>
        <div class="gallery-editor__link">
          <LabeledField label="Or paste an image link">
            <v-text-field
              v-model="linkDraft"
              placeholder="https://"
              density="compact"
              hide-details
              @keydown.enter.prevent="commitLink"
            />
          </LabeledField>
          <AppButton size="sm" icon="mdi-check" class="gallery-editor__commit" @click="commitLink">
            Add link
          </AppButton>
        </div>
      </div>
      <div v-else-if="adding === MediaKind.Video" class="gallery-editor__form">
        <LabeledField
          label="YouTube links"
          required
          hint="youtube.com or youtu.be links, one per line."
        >
          <v-textarea
            v-model="videoDraft"
            placeholder="https://www.youtube.com/watch?v="
            rows="3"
            auto-grow
            density="compact"
            hide-details
          />
        </LabeledField>
        <AppButton size="sm" icon="mdi-check" class="gallery-editor__commit" @click="commitVideos">
          Add videos
        </AppButton>
      </div>
    </v-expand-transition>
    <p v-if="problem" class="gallery-editor__problem">{{ problem }}</p>
    <input
      ref="fileInput"
      type="file"
      accept="image/*"
      multiple
      class="hidden-file-input"
      @change="onFilesPicked"
    />

    <!-- List -->
    <ul v-if="items.length" class="gallery-editor__list">
      <li v-for="(item, i) in items" :key="keyOf(item)" class="gallery-editor__row">
        <span class="gallery-editor__thumb">
          <img :src="thumbOf(item)" alt="" />
          <span v-if="item.kind === MediaKind.Video" class="gallery-editor__tag">VIDEO</span>
        </span>
        <span class="gallery-editor__body">
          <v-text-field
            v-model="item.description"
            :maxlength="GALLERY_LIMITS.maxDescription"
            placeholder="Description (optional)"
            density="compact"
            hide-details
          />
          <StatusTag v-if="isStagedFile(item.url)" variant="warn">Uploads on save</StatusTag>
        </span>
        <span class="gallery-editor__actions">
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === 0 }"
            aria-label="Move up"
            @click="moveItem(items, i, -1)"
          >
            <v-icon size="18">mdi-arrow-up</v-icon>
          </button>
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === items.length - 1 }"
            aria-label="Move down"
            @click="moveItem(items, i, 1)"
          >
            <v-icon size="18">mdi-arrow-down</v-icon>
          </button>
          <button
            type="button"
            class="icon-btn icon-btn--danger"
            aria-label="Remove"
            @click="items.splice(i, 1)"
          >
            <v-icon size="18">mdi-delete</v-icon>
          </button>
        </span>
      </li>
    </ul>
    <p v-else class="gallery-editor__empty">No images or videos yet.</p>

    <GameBananaImagePicker
      v-model="pickerOpen"
      :mod-id="gameBananaModId"
      :existing-urls="linkedUrls"
      :remaining="GALLERY_LIMITS.maxItems - items.length"
      @add="addFromGameBanana"
    />
  </div>
</template>

<script setup>
import { ref, computed, onBeforeUnmount } from 'vue'
import { moveItem } from '@/services/listUtils'
import { youtubeId, youtubeWatchUrl, youtubeThumbUrl } from '@/services/youtube'
import { droppedUrl } from '@/services/dropData'
import { modIdFromUrl } from '@/services/gamebanana'
import { isStagedFile } from '@/composables/useImageUpload'
import { MediaKind, GALLERY_LIMITS } from '@/globals'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import StatusTag from '@/components/StatusTag.vue'
import GameBananaImagePicker from '@/components/GameBananaImagePicker.vue'

const items = defineModel({ type: Array, default: () => [] })
const props = defineProps({
  modPageUrl: { type: String, default: '' },
})

const gameBananaModId = computed(() => modIdFromUrl(props.modPageUrl))
const pickerOpen = ref(false)
const linkedUrls = computed(() =>
  items.value.map((item) => item.url).filter((url) => !isStagedFile(url))
)

const maxMegabytes = GALLERY_LIMITS.maxBytes / (1024 * 1024)
const isFull = computed(() => items.value.length >= GALLERY_LIMITS.maxItems)

const adding = ref(null)
const linkDraft = ref('')
const videoDraft = ref('')
const isDragging = ref(false)
const fileInput = ref(null)
const problem = ref('')

const toggleAdd = (kind) => {
  adding.value = adding.value === kind ? null : kind
  problem.value = ''
}

const plural = (count, word) => `${count} ${word}${count === 1 ? '' : 's'}`

const addAll = (candidates) => {
  const skipped = {}
  const skip = (reason) => (skipped[reason] = (skipped[reason] ?? 0) + 1)
  for (const candidate of candidates) {
    if (candidate.skip) skip(candidate.skip)
    else if (items.value.some((item) => item.url === candidate.url)) skip('already in the gallery')
    else if (isFull.value) skip(`over the limit of ${GALLERY_LIMITS.maxItems}`)
    else items.value.push({ description: '', ...candidate })
  }
  problem.value = Object.entries(skipped)
    .map(([reason, count]) => `${plural(count, 'item')} left out: ${reason}.`)
    .join(' ')
  return !problem.value
}

const imageFromFile = (file) => {
  if (!file.type.startsWith('image/')) return { skip: 'not an image' }
  if (file.size > GALLERY_LIMITS.maxBytes) return { skip: `larger than ${maxMegabytes} MB` }
  return { kind: MediaKind.Image, url: file }
}

const imageFromLink = (link) =>
  /^https:\/\/\S+$/i.test(link)
    ? { kind: MediaKind.Image, url: link }
    : { skip: 'not an https link' }

const addFiles = (files) => addAll(Array.from(files ?? []).map(imageFromFile))

const addDropped = (dataTransfer) => {
  if (dataTransfer?.files?.length) return addFiles(dataTransfer.files)
  const url = droppedUrl(dataTransfer)
  if (!url) return false
  // A dragged YouTube link is a video, anything else an image
  const id = youtubeId(url)
  return addAll([id ? { kind: MediaKind.Video, url: youtubeWatchUrl(id) } : imageFromLink(url)])
}
defineExpose({ addDropped })

const addFromGameBanana = (shots) =>
  addAll(
    shots.map((shot) => ({
      ...imageFromLink(shot.url),
      description: (shot.description ?? '').slice(0, GALLERY_LIMITS.maxDescription),
    }))
  )

const pickFiles = () => fileInput.value?.click()

const onFilesPicked = (event) => {
  addFiles(event.target.files)
  event.target.value = ''
}

const onZoneDrop = (event) => {
  isDragging.value = false
  addDropped(event.dataTransfer)
}

const commitLink = () => {
  const link = linkDraft.value.trim()
  if (!link) return
  if (addAll([imageFromLink(link)])) linkDraft.value = ''
}

const commitVideos = () => {
  const links = videoDraft.value.split(/\s+/).filter(Boolean)
  if (!links.length) return
  const ok = addAll(
    links.map((link) => {
      const id = youtubeId(link)
      return id
        ? { kind: MediaKind.Video, url: youtubeWatchUrl(id) }
        : { skip: 'not a YouTube link' }
    })
  )
  if (ok) {
    videoDraft.value = ''
    adding.value = null
  }
}

// Picked file has no address until it is uploaded
const objectUrls = new Map()
const previewOf = (file) => {
  if (!objectUrls.has(file)) objectUrls.set(file, URL.createObjectURL(file))
  return objectUrls.get(file)
}
onBeforeUnmount(() => {
  for (const url of objectUrls.values()) URL.revokeObjectURL(url)
})

const thumbOf = (item) => {
  if (item.kind === MediaKind.Video) return youtubeThumbUrl(youtubeId(item.url))
  return isStagedFile(item.url) ? previewOf(item.url) : item.url
}

const keyOf = (item) => (isStagedFile(item.url) ? previewOf(item.url) : item.url)
</script>

<style scoped>
.gallery-editor {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.gallery-editor__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.gallery-editor__count {
  font-family: var(--font-mono);
  font-size: 13px;
  color: var(--tx-2);
}

.gallery-editor__add {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.gallery-editor__form {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 14px;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.gallery-editor__form > .btn {
  align-self: flex-start;
}

.gallery-editor__link {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: 12px;
  align-items: end;
}

.dropzone {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  min-height: 120px;
  padding: 16px;
  border: 1px dashed var(--line-2);
  background: var(--panel);
  color: var(--tx-2);
  font-size: 14px;
  text-align: center;
  cursor: pointer;
  transition: border-color var(--dur-fast) var(--ease);
}

.dropzone:hover,
.dropzone:focus-visible,
.dropzone--dragging {
  border-color: var(--white);
}

.dropzone__hint {
  font-size: 12px;
  color: var(--tx-3);
}

.hidden-file-input {
  display: none;
}

.gallery-editor__problem {
  margin: 0;
  color: var(--warn);
  font-size: 13px;
}

.gallery-editor__commit {
  margin-bottom: 5px;
}

.gallery-editor__list {
  margin: 0;
  padding: 0;
  list-style: none;
}

.gallery-editor__row {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 8px 0;
  border-bottom: 1px solid var(--line);
}

.gallery-editor__row:last-child {
  border-bottom: 0;
}

.gallery-editor__thumb {
  position: relative;
  flex: none;
  width: 112px;
  aspect-ratio: 16 / 9;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.gallery-editor__thumb img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.gallery-editor__tag {
  position: absolute;
  left: 4px;
  bottom: 4px;
  padding: 1px 5px;
  background: var(--bg);
  color: var(--white);
  font-family: var(--font-condensed);
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.06em;
}

.gallery-editor__body {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 6px;
}

.gallery-editor__body > :first-child {
  width: 100%;
}

.gallery-editor__actions {
  display: flex;
  gap: 2px;
  flex: none;
}

.gallery-editor__empty {
  margin: 0;
  color: var(--tx-3);
  font-size: 13px;
}

.icon-btn {
  display: flex;
  padding: 4px;
  border: 0;
  background: none;
  color: var(--tx-2);
  cursor: pointer;
  transition: color var(--dur-fast) var(--ease);
}

.icon-btn:hover {
  color: var(--white);
}

.icon-btn--danger:hover {
  color: var(--err);
}

.icon-btn--hidden {
  visibility: hidden;
  pointer-events: none;
}

@media (max-width: 959px) {
  .gallery-editor__commit {
    margin-bottom: 0;
  }

  .gallery-editor__thumb {
    width: 80px;
  }
}
</style>
