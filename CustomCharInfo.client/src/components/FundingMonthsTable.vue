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
        <tr v-for="month in newestFirst" :key="month.month">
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
</template>

<script setup>
import { computed } from 'vue'
import { monthLabel, formatUsd } from '@/services/funding'
import TableScroll from '@/components/TableScroll.vue'
import StatusTag from '@/components/StatusTag.vue'

const props = defineProps({
  months: { type: Array, default: () => [] },
})

const STATUS = {
  funded: { label: 'Funded', variant: 'ok' },
  'in-progress': { label: 'In progress', variant: 'warn' },
  upcoming: { label: 'Upcoming', variant: 'neutral' },
}

const newestFirst = computed(() => [...props.months].reverse())
</script>
