<template>
  <router-link v-if="funding" :to="{ name: 'Support' }" class="funding-strip">
    <span>UMC is community funded</span>
    <FundingBar
      class="funding-strip__bar"
      :covered="funding.target.covered"
      :cost="funding.target.cost"
      tone="quiet"
    />
    <span class="funding-strip__amount">
      {{ monthName(funding.target.month) }}: {{ formatUsd(funding.target.covered) }} of
      {{ formatUsd(funding.target.cost) }}
    </span>
  </router-link>
</template>

<script setup>
import { useFunding } from '@/composables/useFunding'
import { monthName, formatUsd } from '@/services/funding'
import FundingBar from '@/components/FundingBar.vue'

const { funding } = useFunding()
</script>

<style scoped>
.funding-strip {
  display: inline-flex;
  align-items: center;
  flex-wrap: wrap;
  justify-content: center;
  gap: 6px 12px;
  color: var(--tx-2);
  font-size: 12px;
  text-decoration: none;
}

.funding-strip:hover {
  color: var(--white);
}

.funding-strip__bar {
  --bar-height: 3px;
  width: 120px;
}

.funding-strip__amount {
  font-family: var(--font-mono);
}
</style>
