<template>
  <span
    class="funding-bar"
    :class="`funding-bar--${tone}`"
    role="progressbar"
    aria-valuemin="0"
    aria-valuemax="100"
    :aria-valuenow="percent"
    :aria-label="label"
  >
    <span class="funding-bar__fill" :style="{ width: `${percent}%` }"></span>
  </span>
</template>

<script setup>
import { computed } from 'vue'
import { coveredPercent } from '@/services/funding'

const props = defineProps({
  covered: { type: Number, default: 0 },
  cost: { type: Number, default: 0 },
  tone: { type: String, default: 'plain' },
  label: { type: String, default: 'Share of the month covered' },
})

const percent = computed(() => coveredPercent(props.covered, props.cost))
</script>

<style scoped>
.funding-bar {
  display: block;
  height: var(--bar-height, 8px);
  background: var(--line);
}

.funding-bar__fill {
  display: block;
  height: 100%;
  background: var(--tx);
}

.funding-bar--ok .funding-bar__fill {
  background: var(--ok);
}

.funding-bar--quiet .funding-bar__fill {
  background: var(--tx-2);
}
</style>
