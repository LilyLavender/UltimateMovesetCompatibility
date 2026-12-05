<template>
  <PageShell
    title="Compatibility votes"
    tier="wide"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
    lede="Every pair of movesets with at least one vote."
  >
    <LabeledField label="Search" class="search-field">
      <v-text-field
        v-model="search"
        placeholder="Moveset or user"
        density="compact"
        hide-details
        clearable
        prepend-inner-icon="mdi-magnify"
      />
    </LabeledField>

    <SectionHeading title="Voted pairs" :count="filteredRows.length" />
    <SkeletonTable v-if="loading" :headers="headers.map((h) => h.title)" :rows="8" />
    <TableScroll v-else min-width="820px" class="reveal">
      <v-data-table
        v-model:expanded="expanded"
        :items="filteredRows"
        :headers="headers"
        :items-per-page="25"
        item-value="key"
        density="comfortable"
        show-expand
      >
        <template #item.name1="{ item }">
          <router-link :to="detailRoute(item.moveset1)" class="pair-link">
            {{ item.name1 }}
          </router-link>
        </template>
        <template #item.name2="{ item }">
          <router-link :to="detailRoute(item.moveset2)" class="pair-link">
            {{ item.name2 }}
          </router-link>
        </template>
        <template #item.compatibleCount="{ value }">
          <StatusTag v-if="value" variant="ok">{{ value }}</StatusTag>
          <span v-else class="faint">0</span>
        </template>
        <template #item.incompatibleCount="{ value }">
          <StatusTag v-if="value" variant="err">{{ value }}</StatusTag>
          <span v-else class="faint">0</span>
        </template>
        <template #item.actions="{ item }">
          <AppButton
            v-if="item.incompatibleCount"
            size="sm"
            variant="ghost"
            icon="mdi-thumb-down-outline"
            @click="confirmRemove(item)"
          >
            Remove not compatible
          </AppButton>
        </template>
        <template #expanded-row="{ columns, item }">
          <tr class="expanded-row">
            <td :colspan="columns.length">
              <div class="voters">
                <div v-for="group in voterGroups(item)" :key="group.title" class="voters__block">
                  <h3 class="voters__title">{{ group.title }}</h3>
                  <p v-if="!group.votes.length" class="faint">None</p>
                  <ul v-else class="voter-list">
                    <li v-for="(vote, i) in group.votes" :key="i">
                      <span>{{ vote.userName }}</span>
                      <span class="faint">{{ formatDate(vote.createdAt) }}</span>
                    </li>
                  </ul>
                </div>
              </div>
            </td>
          </tr>
        </template>
      </v-data-table>
    </TableScroll>

    <!-- Remove confirmation -->
    <v-dialog v-bind="dialogProps" v-model="removeOpen" max-width="480px">
      <v-card>
        <v-card-title class="dialog-title">Remove not compatible votes?</v-card-title>
        <v-card-text>
          {{ removeTarget?.incompatibleCount }} not compatible
          {{ removeTarget?.incompatibleCount === 1 ? 'vote' : 'votes' }} on
          {{ removeTarget?.name1 }} + {{ removeTarget?.name2 }} will be deleted.
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <AppButton variant="ghost" @click="removeOpen = false">Cancel</AppButton>
          <AppButton variant="danger" icon="mdi-delete" :busy="removing" @click="removeVotes">
            Remove
          </AppButton>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { format } from 'date-fns'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { useDialogProps } from '@/composables/useDialogProps'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import StatusTag from '@/components/StatusTag.vue'
import TableScroll from '@/components/TableScroll.vue'
import SkeletonTable from '@/components/SkeletonTable.vue'

const notify = useNotify()
const dialogProps = useDialogProps()

const pairs = ref([])
const loading = ref(true)
const search = ref('')
const expanded = ref([])
const removeTarget = ref(null)
const removeOpen = ref(false)
const removing = ref(false)

const headers = [
  { title: 'Moveset', key: 'name1' },
  { title: 'Moveset', key: 'name2' },
  { title: 'Total', key: 'total', align: 'end' },
  { title: 'Compatible', key: 'compatibleCount', align: 'end' },
  { title: 'Not compatible', key: 'incompatibleCount', align: 'end' },
  { title: '', key: 'actions', sortable: false, align: 'end' },
]

const formatDate = (date) => (date ? format(new Date(date), 'PP') : '')
const nameOf = (m) => (m.subtitle ? `${m.name} (${m.subtitle})` : m.name)
const voterGroups = (row) => [
  { title: 'Voted compatible', votes: row.compatibleVotes ?? [] },
  { title: 'Voted not compatible', votes: row.incompatibleVotes ?? [] },
]
const voterNames = (p) =>
  [...(p.compatibleVotes ?? []), ...(p.incompatibleVotes ?? [])].map((v) => v.userName)
const detailRoute = (m) => ({ name: 'MovesetDetail', params: { movesetId: m.movesetId } })

const rows = computed(() =>
  pairs.value.map((p) => ({
    ...p,
    key: `${p.moveset1.movesetId}-${p.moveset2.movesetId}`,
    name1: nameOf(p.moveset1),
    name2: nameOf(p.moveset2),
    total: p.compatibleCount + p.incompatibleCount,
    searchText: [
      nameOf(p.moveset1),
      nameOf(p.moveset2),
      p.moveset1.slottedId,
      p.moveset2.slottedId,
      ...voterNames(p),
    ]
      .filter(Boolean)
      .join(' ')
      .toLowerCase(),
  }))
)

const filteredRows = computed(() => {
  const term = (search.value ?? '').trim().toLowerCase()
  return term ? rows.value.filter((r) => r.searchText.includes(term)) : rows.value
})

async function load() {
  try {
    const res = await api.get('/compatibility/admin/pairs')
    pairs.value = res.data
  } catch (err) {
    notify.error('Failed to load compatibility votes.', err)
  } finally {
    loading.value = false
  }
}

function confirmRemove(row) {
  removeTarget.value = row
  removeOpen.value = true
}

async function removeVotes() {
  const row = removeTarget.value
  if (!row) return
  removing.value = true
  try {
    const res = await api.delete('/compatibility/admin/pairs', {
      params: { moveset1: row.moveset1.movesetId, moveset2: row.moveset2.movesetId },
    })
    notify.success(
      `Removed ${res.data.removed} not compatible ${res.data.removed === 1 ? 'vote' : 'votes'}.`
    )
    removeOpen.value = false
    await load()
  } catch (err) {
    notify.error('Could not remove the votes.', err)
  } finally {
    removing.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.search-field {
  max-width: 480px;
}

.pair-link {
  color: var(--white);
}

.expanded-row td {
  background: var(--panel-2) !important;
  padding: 14px 16px 14px 56px;
  white-space: normal;
}

.voters {
  display: flex;
  flex-wrap: wrap;
  gap: 16px 48px;
}

.voters__title {
  margin: 0 0 6px;
  color: var(--tx-2);
  font-family: var(--font-condensed);
  font-size: 13px;
  font-weight: 700;
  text-transform: uppercase;
}

.voter-list {
  display: flex;
  flex-direction: column;
  gap: 4px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.voter-list li {
  display: flex;
  gap: 12px;
}

.dialog-title {
  font-family: var(--font-condensed);
  font-weight: 700;
  text-transform: uppercase;
}
</style>
