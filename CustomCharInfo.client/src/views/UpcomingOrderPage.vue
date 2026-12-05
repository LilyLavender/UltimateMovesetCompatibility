<template>
  <PageShell
    title="Upcoming order"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
    lede="The order of Upcoming releases on the home page."
  >
    <div class="actions">
      <AppButton variant="primary" icon="mdi-content-save" :busy="saving" @click="save">
        Save order
      </AppButton>
      <span v-if="dirty" class="faint">Unsaved changes</span>
    </div>

    <SectionHeading title="Placed" :count="placed.length" />
    <Skeleton v-if="loading" height="120px" />
    <section v-else class="panel reveal">
      <p v-if="!placed.length" class="faint empty">
        Nothing placed. Home is using the default order.
      </p>
      <ol v-else class="order-list">
        <li v-for="(moveset, i) in placed" :key="moveset.movesetId" class="order-row">
          <span class="order-row__position mono">{{ i + 1 }}</span>
          <span class="order-row__name">{{ nameOf(moveset) }}</span>
          <span class="order-row__date faint">{{ dateOf(moveset) }}</span>
          <span class="order-row__actions">
            <AppButton
              size="sm"
              variant="ghost"
              icon="mdi-arrow-up"
              aria-label="Move up"
              :disabled="i === 0"
              @click="move(i, -1)"
            />
            <AppButton
              size="sm"
              variant="ghost"
              icon="mdi-arrow-down"
              aria-label="Move down"
              :disabled="i === placed.length - 1"
              @click="move(i, 1)"
            />
            <AppButton
              size="sm"
              variant="ghost"
              icon="mdi-close"
              aria-label="Remove from the order"
              @click="unplace(i)"
            />
          </span>
        </li>
      </ol>
    </section>

    <SectionHeading title="Not placed" :count="unplaced.length" />
    <Skeleton v-if="loading" height="120px" />
    <section v-else class="panel reveal">
      <p v-if="!unplaced.length" class="faint empty">Every upcoming moveset is placed.</p>
      <ul v-else class="order-list">
        <li v-for="moveset in unplaced" :key="moveset.movesetId" class="order-row">
          <span class="order-row__name">{{ nameOf(moveset) }}</span>
          <span class="order-row__date faint">{{ dateOf(moveset) }}</span>
          <span class="order-row__actions">
            <AppButton size="sm" variant="ghost" icon="mdi-plus" @click="place(moveset)">
              Place
            </AppButton>
          </span>
        </li>
      </ul>
    </section>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { format } from 'date-fns'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { moveItem } from '@/services/listUtils'
import { localDateToDateOnlyString, dateOnlyStringToLocalDate } from '@/services/dateOnly'
import { upcomingCandidates, orderUpcoming } from '@/services/upcoming'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import AppButton from '@/components/AppButton.vue'
import Skeleton from '@/components/Skeleton.vue'

const notify = useNotify()

const candidates = ref([])
const placedIds = ref([])
const savedIds = ref([])
const loading = ref(true)
const saving = ref(false)

const byId = computed(() => new Map(candidates.value.map((m) => [m.movesetId, m])))
const placed = computed(() => placedIds.value.map((id) => byId.value.get(id)).filter(Boolean))
const unplaced = computed(() =>
  orderUpcoming(
    candidates.value
      .filter((m) => !placedIds.value.includes(m.movesetId))
      .map((m) => ({ ...m, upcomingSortOrder: null }))
  )
)
const dirty = computed(() => placedIds.value.join() !== savedIds.value.join())

const nameOf = (m) => (m.subtitle ? `${m.moddedCharName} (${m.subtitle})` : m.moddedCharName)
const dateOf = (m) =>
  m.releaseDate ? format(dateOnlyStringToLocalDate(m.releaseDate), 'PP') : 'No date'

function move(i, dir) {
  moveItem(placedIds.value, i, dir)
}

function unplace(i) {
  placedIds.value.splice(i, 1)
}

function place(moveset) {
  placedIds.value.push(moveset.movesetId)
}

async function load() {
  try {
    const res = await api.get('/movesets', { params: { adminPickOnly: true } })
    const today = localDateToDateOnlyString(new Date())
    candidates.value = upcomingCandidates(res.data, today)
    placedIds.value = orderUpcoming(candidates.value)
      .filter((m) => m.upcomingSortOrder != null)
      .map((m) => m.movesetId)
    savedIds.value = [...placedIds.value]
  } catch (err) {
    notify.error('Failed to load upcoming movesets.', err)
  } finally {
    loading.value = false
  }
}

async function save() {
  saving.value = true
  try {
    await api.post('/movesets/set-upcoming-order', { movesetIds: placedIds.value })
    savedIds.value = [...placedIds.value]
    notify.success('Upcoming order saved.')
  } catch (err) {
    notify.error('Could not save the order.', err)
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.actions {
  display: flex;
  align-items: center;
  gap: 14px;
}

.empty {
  margin: 0;
}

.order-list {
  margin: 0;
  padding: 0;
  list-style: none;
}

.order-row {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 6px 0;
  border-bottom: 1px solid var(--line);
}

.order-row:last-child {
  border-bottom: 0;
}

.order-row__position {
  width: 28px;
  color: var(--tx-2);
}

.order-row__name {
  flex: 1;
  min-width: 0;
}

.order-row__actions {
  display: inline-flex;
  gap: 4px;
}
</style>
