<template>
  <PageShell
    title="Moveset views"
    tier="standard"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
    lede="How many times each moveset's page has been opened."
  >
    <LabeledField label="Search" class="search-field">
      <v-text-field
        v-model="search"
        placeholder="Moveset name or ID"
        density="compact"
        hide-details
        clearable
        prepend-inner-icon="mdi-magnify"
      />
    </LabeledField>

    <SectionHeading title="Movesets" :count="filteredRows.length" />
    <SkeletonTable v-if="loading" :headers="headers.map((h) => h.title)" :rows="10" />
    <TableScroll v-else min-width="640px" class="reveal">
      <v-data-table
        :items="filteredRows"
        :headers="headers"
        :sort-by="defaultSort"
        :items-per-page="50"
        item-value="movesetId"
        density="comfortable"
      >
        <template #item.displayName="{ item }">
          <router-link
            :to="{ name: 'MovesetDetail', params: { movesetId: item.movesetId } }"
            class="name-link"
          >
            {{ item.displayName }}
          </router-link>
        </template>
        <template #item.slottedId="{ value }">
          <span class="mono">{{ value }}</span>
        </template>
        <template #item.lastViewedAt="{ value }">
          <span v-if="value">{{ formatDate(value) }}</span>
          <span v-else class="faint">Never</span>
        </template>
      </v-data-table>
    </TableScroll>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { format } from 'date-fns'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import LabeledField from '@/components/LabeledField.vue'
import TableScroll from '@/components/TableScroll.vue'
import SkeletonTable from '@/components/SkeletonTable.vue'

const notify = useNotify()

const movesets = ref([])
const loading = ref(true)
const search = ref('')

const headers = [
  { title: 'Moveset', key: 'displayName' },
  { title: 'ID', key: 'slottedId' },
  { title: 'Views', key: 'viewCount', align: 'end' },
  { title: 'Likes', key: 'likeCount', align: 'end' },
  { title: 'Last viewed', key: 'lastViewedAt' },
]
const defaultSort = [{ key: 'viewCount', order: 'desc' }]

const formatDate = (date) => format(new Date(date), 'PP p')

const rows = computed(() =>
  movesets.value.map((m) => ({
    ...m,
    displayName: m.subtitle ? `${m.name} (${m.subtitle})` : m.name,
  }))
)

const filteredRows = computed(() => {
  const term = (search.value ?? '').trim().toLowerCase()
  if (!term) return rows.value
  return rows.value.filter((r) => `${r.displayName} ${r.slottedId}`.toLowerCase().includes(term))
})

onMounted(async () => {
  try {
    const res = await api.get('/movesets/admin/views')
    movesets.value = res.data
  } catch (err) {
    notify.error('Failed to load moveset views.', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.search-field {
  max-width: 480px;
}

.name-link {
  color: var(--white);
}
</style>
