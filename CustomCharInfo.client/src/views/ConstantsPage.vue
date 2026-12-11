<template>
  <PageShell
    title="Global constants"
    tier="wide"
    lede="Every global constant a listed moveset uses. Movesets that share a value are only compatible with caveats, so pick one that is not here."
  >
    <template #subnav>
      <SubNav section="movesets" label="Movesets" />
    </template>

    <div class="constants-toolbar">
      <LabeledField label="Search" class="constants-toolbar__search">
        <v-text-field
          v-model="search"
          placeholder="Value, moveset, or use"
          density="compact"
          hide-details
          clearable
          prepend-inner-icon="mdi-magnify"
        />
      </LabeledField>
      <LabeledField label="Kind">
        <v-select
          v-model="kindFilter"
          :items="kindOptions"
          item-title="title"
          item-value="value"
          placeholder="Any"
          clearable
          density="compact"
          hide-details
        />
      </LabeledField>
      <p class="constants-toolbar__count">
        {{ filteredRows.length }} in use
        <router-link :to="{ name: 'ConstantsGuide' }" class="constants-toolbar__help">
          Learn more about constants
        </router-link>
      </p>
    </div>

    <SkeletonTable
      v-if="loading"
      :headers="['Value', 'Kind', 'Used by', '']"
      :columns="[1.2, 2, 0.8, 0.4]"
      :rows="8"
    />
    <EmptyState
      v-else-if="!rows.length"
      icon="mdi-pound"
      message="No constants listed yet. Modders add the ones a moveset uses on its form."
    />
    <TableScroll v-else min-width="520px" class="reveal">
      <v-data-table
        v-model:expanded="expanded"
        :items="filteredRows"
        :headers="headers"
        :items-per-page="25"
        item-value="key"
        show-expand
        class="constants-table"
      >
        <template #item.value="{ value }">
          <span class="mono">{{ formatOffset(value) }}</span>
        </template>
        <template #item.kind="{ value }">
          <StatusTag variant="neutral" :label="CONSTANT_KIND_NAMES[value]" />
        </template>
        <template #item.usedByCount="{ item }">
          <button
            type="button"
            class="usedby"
            :title="`Show the movesets using ${formatOffset(item.value)}`"
            @click="toggleExpanded(item.key)"
          >
            {{ item.usedByCount }}
          </button>
        </template>

        <template #expanded-row="{ columns, item }">
          <tr class="expanded-row">
            <td :colspan="columns.length" class="expanded-cell">
              <h3 class="expanded__title">Used by</h3>
              <ul class="usedby-list">
                <li v-for="use in item.uses" :key="use.movesetId">
                  <router-link
                    :to="{ name: 'MovesetDetail', params: { movesetId: use.movesetId } }"
                  >
                    {{ use.moddedCharName }}
                  </router-link>
                  <span class="mono faint">{{ use.slottedId }}</span>
                  <span v-if="use.description">{{ use.description }}</span>
                  <em v-else class="faint">(unknown usage)</em>
                </li>
              </ul>
            </td>
          </tr>
        </template>
      </v-data-table>
    </TableScroll>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { formatOffset, normalizeOffset } from '@/services/offsets'
import { ConstantKind, CONSTANT_KIND_NAMES } from '@/globals'
import PageShell from '@/components/PageShell.vue'
import SubNav from '@/components/SubNav.vue'
import LabeledField from '@/components/LabeledField.vue'
import StatusTag from '@/components/StatusTag.vue'
import TableScroll from '@/components/TableScroll.vue'
import SkeletonTable from '@/components/SkeletonTable.vue'
import EmptyState from '@/components/EmptyState.vue'

const notify = useNotify()

const rows = ref([])
const loading = ref(true)
const search = ref('')
const kindFilter = ref(null)
const expanded = ref([])

const kindOptions = Object.values(ConstantKind).map((value) => ({
  value,
  title: CONSTANT_KIND_NAMES[value],
}))

// Sort by number instead of spelling
const byHex = (a, b) => parseInt(a, 16) - parseInt(b, 16)

const headers = [
  { title: 'Value', key: 'value', sort: byHex },
  { title: 'Kind', key: 'kind', sortable: false },
  { title: 'Used by', key: 'usedByCount', width: '1%', align: 'end' },
]

const groupByConstant = (uses) => {
  const groups = new Map()
  for (const use of uses) {
    const key = `${use.kind}:${use.value}`
    if (!groups.has(key)) groups.set(key, [])
    groups.get(key).push(use)
  }
  return [...groups].map(([key, list]) => ({
    key,
    value: list[0].value,
    kind: list[0].kind,
    uses: list,
    usedByCount: list.length,
  }))
}

const filteredRows = computed(() => {
  const term = (search.value ?? '').trim().toLowerCase()
  // normalize so "0x1F" and "1f" find the same value
  const asHex = normalizeOffset(term)
  return rows.value.filter((r) => {
    if (kindFilter.value && r.kind !== kindFilter.value) return false
    if (!term) return true
    if (asHex && r.value.includes(asHex)) return true
    return r.uses.some((u) =>
      `${u.moddedCharName} ${u.slottedId} ${u.description ?? ''}`.toLowerCase().includes(term)
    )
  })
})

const toggleExpanded = (key) => {
  expanded.value = expanded.value.includes(key)
    ? expanded.value.filter((k) => k !== key)
    : [...expanded.value, key]
}

onMounted(async () => {
  try {
    const res = await api.get('/constants')
    rows.value = groupByConstant(res.data)
  } catch (err) {
    notify.error('Failed to load constants.', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.constants-toolbar {
  display: grid;
  grid-template-columns: 2fr 1fr auto;
  gap: 12px 16px;
  align-items: end;
  margin-bottom: 16px;
}

.constants-toolbar__count {
  display: flex;
  gap: 16px;
  margin: 0 0 10px;
  color: var(--tx-2);
  font-size: 13px;
  white-space: nowrap;
}

.constants-toolbar__help {
  color: var(--tx-2);
}

.usedby {
  min-width: 34px;
  padding: 2px 8px;
  border: 1px solid var(--line-2);
  background: transparent;
  color: var(--tx);
  font: inherit;
  font-family: var(--font-mono);
  font-size: 13px;
  cursor: pointer;
  transition:
    background-color var(--dur-fast) var(--ease),
    color var(--dur-fast) var(--ease);
}

.usedby:hover {
  background: var(--white);
  color: #000;
}

.expanded-row td {
  background: var(--panel-2) !important;
  padding: 14px 16px 14px 56px;
  white-space: normal;
}

.expanded__title {
  margin: 0 0 8px;
  font-size: 15px;
}

.usedby-list {
  margin: 0;
  padding: 0;
  list-style: none;
  display: flex;
  flex-direction: column;
  gap: 4px;
  font-size: 14px;
}

.usedby-list li {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
  align-items: baseline;
}

@media (max-width: 959px) {
  .constants-toolbar {
    grid-template-columns: 1fr 1fr;
  }

  .constants-toolbar__search {
    grid-column: span 2;
  }

  .expanded-row td {
    padding-left: 16px;
  }
}
</style>
