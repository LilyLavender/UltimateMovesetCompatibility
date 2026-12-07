<template>
  <PageShell
    title="Vtable slots"
    tier="standard"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
    lede="Rename fighter and weapon vtable slots."
  >
    <div class="slots-toolbar">
      <LabeledField label="Vtable">
        <v-select v-model="target" :items="targetOptions" density="compact" hide-details />
      </LabeledField>
      <LabeledField label="Search">
        <v-text-field
          v-model="search"
          placeholder="Index or name"
          density="compact"
          hide-details
          clearable
          prepend-inner-icon="mdi-magnify"
        />
      </LabeledField>
    </div>

    <SectionHeading title="Slots" :count="filteredSlots.length" />
    <SkeletonTable v-if="loading" :headers="headers.map((h) => h.title)" :rows="10" />
    <TableScroll v-else min-width="520px" class="reveal">
      <v-data-table
        :items="filteredSlots"
        :headers="headers"
        :items-per-page="50"
        item-value="vtableSlotId"
        density="comfortable"
      >
        <template #item.slotIndex="{ value }">
          <span class="mono">{{ value }}</span>
        </template>
        <template #item.name="{ item }">
          <v-text-field
            v-model="drafts[item.vtableSlotId]"
            density="compact"
            hide-details
            maxlength="64"
            :aria-label="`Name of slot ${item.slotIndex}`"
            class="mono-input"
            @keyup.enter="save(item)"
          />
        </template>
        <template #item.actions="{ item }">
          <AppButton
            size="sm"
            :variant="changed(item) ? 'primary' : 'default'"
            :disabled="!changed(item)"
            :busy="savingId === item.vtableSlotId"
            @click="save(item)"
          >
            Save
          </AppButton>
        </template>
      </v-data-table>
    </TableScroll>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { VtableTarget, VTABLE_TARGET_NAMES } from '@/globals'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import TableScroll from '@/components/TableScroll.vue'
import SkeletonTable from '@/components/SkeletonTable.vue'

const notify = useNotify()

const slots = ref([])
const drafts = ref({})
const loading = ref(true)
const search = ref('')
const target = ref(VtableTarget.Fighter)
const savingId = ref(null)

const targetOptions = [VtableTarget.Fighter, VtableTarget.Weapon].map((value) => ({
  title: VTABLE_TARGET_NAMES[value],
  value,
}))

const headers = [
  { title: 'Index', key: 'slotIndex', width: '1%', align: 'end' },
  { title: 'Name', key: 'name' },
  { title: '', key: 'actions', width: '1%', sortable: false },
]

const filteredSlots = computed(() => {
  const term = (search.value ?? '').trim().toLowerCase()
  return slots.value.filter(
    (s) =>
      s.target === target.value &&
      (!term || `${s.slotIndex} ${s.name}`.toLowerCase().includes(term))
  )
})

const draftOf = (slot) => (drafts.value[slot.vtableSlotId] ?? '').trim()
const changed = (slot) => draftOf(slot).length > 0 && draftOf(slot) !== slot.name

const save = async (slot) => {
  if (!changed(slot)) return
  const name = draftOf(slot)
  savingId.value = slot.vtableSlotId
  try {
    await api.put(`/hooks/vtable-slots/${slot.vtableSlotId}`, { name })
    slot.name = name
    drafts.value[slot.vtableSlotId] = name
    notify.success(`Slot ${slot.slotIndex} renamed to ${name}.`)
  } catch (err) {
    if (err.response?.status === 409 || err.response?.status === 400) {
      notify.warning(err.response.data)
      return
    }
    notify.error('Failed to rename the slot.', err)
  } finally {
    savingId.value = null
  }
}

onMounted(async () => {
  try {
    const res = await api.get('/hooks/vtable-slots')
    slots.value = res.data
    drafts.value = Object.fromEntries(res.data.map((s) => [s.vtableSlotId, s.name]))
  } catch (err) {
    notify.error('Failed to load vtable slots.', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.slots-toolbar {
  display: grid;
  grid-template-columns: 200px minmax(0, 360px);
  gap: 12px 16px;
  margin-bottom: 16px;
}

.mono-input :deep(input) {
  font-family: var(--font-mono);
}

@media (max-width: 959px) {
  .slots-toolbar {
    grid-template-columns: 1fr;
  }
}
</style>
