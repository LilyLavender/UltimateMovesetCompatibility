<template>
  <v-dialog v-bind="dialogProps" v-model="open" max-width="960px" scrollable>
    <v-card>
      <v-card-title class="dialog-title">Pull from GameBanana</v-card-title>
      <v-card-text class="dialog-body">
        <AppLoading v-if="loading" label="Loading screenshots" />
        <p v-else-if="shots === null" class="picker__note">
          Could not read mod page from GameBanana. Check the mod page link and try again.
        </p>
        <p v-else-if="!shots.length" class="picker__note">That mod page has no screenshots.</p>
        <template v-else>
          <div class="picker__head">
            <p class="picker__note">
              Chosen screenshots are added as links to GameBanana's own images with their captions as descriptions.
            </p>
            <AppButton
              variant="ghost"
              size="sm"
              :icon="allChosen ? 'mdi-close' : 'mdi-check-all'"
              :disabled="!selectable.length"
              @click="toggleAll"
            >
              {{ allChosen ? 'Clear selection' : 'Select all' }}
            </AppButton>
          </div>
          <div class="picker__grid">
            <button
              v-for="shot in shots"
              :key="shot.url"
              type="button"
              role="checkbox"
              class="picker__tile"
              :class="{ 'picker__tile--on': isChosen(shot), 'picker__tile--added': isAdded(shot) }"
              :aria-checked="isAdded(shot) || isChosen(shot)"
              :disabled="isAdded(shot)"
              @click="toggle(shot)"
            >
              <img :src="shot.thumbUrl" alt="" loading="lazy" />
              <span class="picker__box">
                <v-icon v-if="isAdded(shot) || isChosen(shot)" size="16">mdi-check</v-icon>
              </span>
              <span v-if="isAdded(shot)" class="picker__added">ADDED</span>
              <span v-if="shot.caption" class="picker__caption">{{ shot.caption }}</span>
            </button>
          </div>
        </template>
      </v-card-text>
      <v-card-actions>
        <span v-if="chosen.length > remaining" class="picker__over">
          Only {{ remaining }} more fit in the gallery.
        </span>
        <span v-else-if="chosen.length" class="picker__count">{{ chosen.length }} chosen</span>
        <v-spacer />
        <AppButton variant="ghost" @click="open = false">Cancel</AppButton>
        <AppButton
          variant="primary"
          icon="mdi-check"
          :disabled="!chosen.length || chosen.length > remaining"
          @click="confirm"
        >
          Add to gallery
        </AppButton>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup>
import { ref, computed, watch } from 'vue'
import { fetchModScreenshots } from '@/services/gamebanana'
import { useDialogProps } from '@/composables/useDialogProps'
import AppButton from '@/components/AppButton.vue'
import AppLoading from '@/components/AppLoading.vue'

// Emits `add` with [{ url, description }]
const dialogProps = useDialogProps()
const open = defineModel({ type: Boolean, default: false })
const props = defineProps({
  modId: { type: Number, default: null },
  existingUrls: { type: Array, default: () => [] },
  remaining: { type: Number, default: 0 },
})
const emit = defineEmits(['add'])

const loading = ref(false)
const shots = ref([])
const chosen = ref([])

watch(open, async (isOpen) => {
  if (!isOpen || !props.modId) return
  chosen.value = []
  loading.value = true
  shots.value = await fetchModScreenshots(props.modId)
  loading.value = false
})

const isAdded = (shot) => props.existingUrls.includes(shot.url)
const isChosen = (shot) => chosen.value.includes(shot.url)

// Everything not in the gallery yet.
const selectable = computed(() => (shots.value ?? []).filter((shot) => !isAdded(shot)))
const allChosen = computed(
  () => selectable.value.length > 0 && selectable.value.every((shot) => isChosen(shot))
)

const toggleAll = () => {
  chosen.value = allChosen.value ? [] : selectable.value.map((shot) => shot.url)
}

const toggle = (shot) => {
  chosen.value = isChosen(shot)
    ? chosen.value.filter((url) => url !== shot.url)
    : [...chosen.value, shot.url]
}

// In the page's own order
const confirm = () => {
  emit(
    'add',
    shots.value.filter(isChosen).map((shot) => ({ url: shot.url, description: shot.caption }))
  )
  open.value = false
}
</script>

<style scoped>
.dialog-title {
  font-family: var(--font-condensed);
  font-weight: 700;
  text-transform: uppercase;
}

.dialog-body {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.picker__note {
  margin: 0;
  color: var(--tx-2);
  font-size: 13px;
}

.picker__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
}

.picker__head .btn {
  flex: none;
}

.picker__grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 12px;
}

.picker__tile {
  position: relative;
  display: flex;
  flex-direction: column;
  padding: 0;
  border: 1px solid var(--line);
  background: var(--panel-2);
  color: var(--tx-2);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: border-color var(--dur-fast) var(--ease);
}

.picker__tile:hover,
.picker__tile:focus-visible,
.picker__tile--on {
  border-color: var(--white);
}

.picker__tile--added {
  cursor: default;
  opacity: 0.55;
}

.picker__tile--added:hover {
  border-color: var(--line);
}

.picker__tile img {
  display: block;
  width: 100%;
  aspect-ratio: 16 / 9;
  object-fit: cover;
}

.picker__box {
  position: absolute;
  top: 6px;
  left: 6px;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 22px;
  height: 22px;
  border: 1px solid var(--white);
  background: var(--bg);
  color: var(--white);
}

.picker__tile--on .picker__box {
  background: var(--white);
  color: var(--bg);
}

.picker__added {
  position: absolute;
  top: 6px;
  right: 6px;
  padding: 2px 6px;
  background: var(--bg);
  color: var(--white);
  font-family: var(--font-condensed);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.06em;
}

.picker__caption {
  padding: 6px 8px;
  font-size: 12px;
  line-height: 1.4;
  overflow-wrap: anywhere;
}

.picker__count,
.picker__over {
  padding-left: 8px;
  font-size: 13px;
  color: var(--tx-2);
}

.picker__over {
  color: var(--warn);
}

@media (max-width: 959px) {
  .picker__grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
</style>
