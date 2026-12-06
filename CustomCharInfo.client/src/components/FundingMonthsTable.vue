<template>
  <TableScroll min-width="480px">
    <v-table density="comfortable">
      <thead>
        <tr>
          <th>Month</th>
          <th>Cost</th>
          <th>Covered</th>
          <th>Status</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="month in shown" :key="month.month">
          <td>{{ monthLabel(month.month) }}</td>
          <td class="mono">{{ formatUsd(month.cost) }}</td>
          <td class="mono">{{ formatUsd(month.covered) }}</td>
          <td>
            <StatusTag :variant="STATUS[month.status]?.variant ?? 'neutral'">
              {{ STATUS[month.status]?.label ?? month.status }}
            </StatusTag>
          </td>
        </tr>
      </tbody>
    </v-table>
  </TableScroll>
  <div v-if="hiddenCount" class="months-more">
    <AppButton variant="ghost" size="sm" icon="mdi-chevron-down" @click="expanded = true">
      Show {{ hiddenCount }} more
    </AppButton>
  </div>
</template>

<script setup>
import { ref, computed } from 'vue'
import { monthLabel, formatUsd } from '@/services/funding'
import TableScroll from '@/components/TableScroll.vue'
import StatusTag from '@/components/StatusTag.vue'
import AppButton from '@/components/AppButton.vue'

const props = defineProps({
  months: { type: Array, default: () => [] },
  limit: { type: Number, default: 0 },
})

const STATUS = {
  funded: { label: 'Funded', variant: 'ok' },
  'in-progress': { label: 'In progress', variant: 'warn' },
  upcoming: { label: 'Upcoming', variant: 'neutral' },
}

const newestFirst = computed(() => [...props.months].reverse())

const expanded = ref(false)
const shown = computed(() =>
  props.limit && !expanded.value ? newestFirst.value.slice(0, props.limit) : newestFirst.value
)
const hiddenCount = computed(() => newestFirst.value.length - shown.value.length)
</script>

<style scoped>
.months-more {
  display: flex;
  justify-content: center;
  margin-top: 12px;
}
</style>
