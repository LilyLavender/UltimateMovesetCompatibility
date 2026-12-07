<template>
  <PageShell
    title="Media picks"
    tier="wide"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
    lede="Choose the gallery items the home page draws from. It shows three at random on each visit."
  >
    <div class="picks-toolbar">
      <LabeledField label="Search" class="picks-toolbar__search">
        <v-text-field
          v-model="search"
          placeholder="Moveset name or ID"
          density="compact"
          hide-details
          clearable
          prepend-inner-icon="mdi-magnify"
        />
      </LabeledField>
      <v-checkbox v-model="pickedOnly" label="Picked only" hide-details density="compact" />
      <v-checkbox
        v-model="withoutPicksOnly"
        label="Only movesets without picks"
        hide-details
        density="compact"
      />
      <p class="picks-toolbar__count">{{ picked.size }} picked</p>
      <AppButton variant="primary" icon="mdi-check" :busy="saving" :disabled="!dirty" @click="save">
        Save
      </AppButton>
    </div>

    <div v-if="loading" class="media-grid">
      <Skeleton v-for="n in 8" :key="n" variant="card" width="100%" class="media-grid__skeleton" />
    </div>
    <EmptyState
      v-else-if="!media.length"
      icon="mdi-image-multiple"
      message="No moveset has a gallery yet."
    />
    <EmptyState v-else-if="!visibleGroups.length" message="Nothing matches that filter." />
    <div v-else class="reveal">
      <section v-for="group in visibleGroups" :key="group.movesetId" class="media-group">
        <h2 class="media-group__name">
          {{ group.name }}
          <span class="media-group__count">{{ group.picked }}/{{ group.items.length }}</span>
        </h2>
        <div class="media-grid">
          <button
            v-for="item in group.visible"
            :key="item.movesetMediaId"
            type="button"
            role="checkbox"
            class="media-tile"
            :class="{ 'media-tile--on': picked.has(item.movesetMediaId) }"
            :aria-checked="picked.has(item.movesetMediaId)"
            @click="toggle(item.movesetMediaId)"
          >
            <span class="media-tile__frame">
              <img :src="mediaThumbUrl(item)" alt="" loading="lazy" />
              <span class="media-tile__box">
                <v-icon v-if="picked.has(item.movesetMediaId)" size="16">mdi-check</v-icon>
              </span>
              <span v-if="item.kind === MediaKind.Video" class="media-tile__tag">VIDEO</span>
            </span>
            <span v-if="item.description" class="media-tile__description">{{
              item.description
            }}</span>
          </button>
        </div>
      </section>
    </div>
  </PageShell>
</template>

<script setup>
import { ref, computed, watch, onMounted } from 'vue'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { MediaKind } from '@/globals'
import { mediaThumbUrl, groupMediaByMoveset, pickedCount } from '@/services/media'
import PageShell from '@/components/PageShell.vue'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import Skeleton from '@/components/Skeleton.vue'
import EmptyState from '@/components/EmptyState.vue'

const notify = useNotify()

const media = ref([])
const loading = ref(true)
const saving = ref(false)
const search = ref('')
const pickedOnly = ref(false)
const withoutPicksOnly = ref(false)

// Filters are mutually exclusive
watch(pickedOnly, (on) => {
  if (on) withoutPicksOnly.value = false
})
watch(withoutPicksOnly, (on) => {
  if (on) pickedOnly.value = false
})

const picked = ref(new Set())
const saved = ref(new Set())

const dirty = computed(
  () =>
    picked.value.size !== saved.value.size || [...picked.value].some((id) => !saved.value.has(id))
)

const groups = computed(() => groupMediaByMoveset(media.value))

// Keep ticked movesets on screen until saving
const visibleGroups = computed(() => {
  const term = (search.value ?? '').trim().toLowerCase()
  return groups.value
    .filter((group) => !withoutPicksOnly.value || pickedCount(group, saved.value) === 0)
    .filter((group) => !term || `${group.name} ${group.slottedId}`.toLowerCase().includes(term))
    .map((group) => ({
      ...group,
      picked: pickedCount(group, picked.value),
      visible: pickedOnly.value
        ? group.items.filter((item) => picked.value.has(item.movesetMediaId))
        : group.items,
    }))
    .filter((group) => group.visible.length)
})

const toggle = (id) => {
  const next = new Set(picked.value)
  if (!next.delete(id)) next.add(id)
  picked.value = next
}

const save = async () => {
  saving.value = true
  try {
    await api.post('/media/set-picks', { mediaIds: [...picked.value] })
    saved.value = new Set(picked.value)
    notify.success('Media picks saved.')
  } catch (err) {
    notify.error('Could not save the media picks.', err)
  } finally {
    saving.value = false
  }
}

onMounted(async () => {
  try {
    const res = await api.get('/media/admin')
    media.value = res.data
    const ids = res.data.filter((m) => m.isPick).map((m) => m.movesetMediaId)
    picked.value = new Set(ids)
    saved.value = new Set(ids)
  } catch (err) {
    notify.error('Failed to load gallery items.', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.picks-toolbar {
  display: flex;
  align-items: flex-end;
  gap: 12px 20px;
  flex-wrap: wrap;
  margin-bottom: 16px;
}

.picks-toolbar__search {
  flex: 1;
  min-width: 240px;
  max-width: 480px;
}

.picks-toolbar__count {
  margin: 0 0 10px auto;
  color: var(--tx-2);
  font-size: 13px;
  white-space: nowrap;
}

.media-group + .media-group {
  margin-top: 28px;
}

.media-group__name {
  margin: 0 0 10px;
  font-family: var(--font-condensed);
  font-size: 16px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.04em;
}

.media-group__count {
  margin-left: 6px;
  font-family: var(--font-body);
  font-size: 12px;
  font-weight: 400;
  letter-spacing: 0;
  color: var(--tx-3);
}

.media-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
  gap: 16px;
}

.media-grid .media-grid__skeleton {
  height: auto;
  aspect-ratio: 16 / 9;
}

.media-tile {
  display: flex;
  flex-direction: column;
  gap: 6px;
  min-width: 0;
  padding: 0;
  border: 0;
  background: none;
  color: var(--tx);
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.media-tile__frame {
  position: relative;
  display: block;
  aspect-ratio: 16 / 9;
  border: 1px solid var(--line);
  background: var(--panel-2);
  transition: border-color var(--dur-fast) var(--ease);
}

.media-tile:hover .media-tile__frame,
.media-tile:focus-visible .media-tile__frame,
.media-tile--on .media-tile__frame {
  border-color: var(--white);
}

.media-tile__frame img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.media-tile__box {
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

.media-tile--on .media-tile__box {
  background: var(--white);
  color: var(--bg);
}

.media-tile__tag {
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

.media-tile__description {
  font-size: 13px;
  line-height: 1.4;
  color: var(--tx-2);
  overflow-wrap: anywhere;
}
</style>
