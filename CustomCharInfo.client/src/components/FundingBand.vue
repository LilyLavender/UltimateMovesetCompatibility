<template>
  <section v-if="funding" class="funding-band panel reveal">
    <div class="funding-band__body">
      <template v-if="funding.fundedThrough">
        <h2 class="funding-band__title">Funded through {{ monthLabel(funding.fundedThrough) }}</h2>
        <p class="funding-band__text">
          Thank you for the support! The goal for {{ monthName(target.month) }}:
          {{ formatUsd(target.covered) }} of {{ formatUsd(target.cost) }} covered.
        </p>
      </template>
      <template v-else>
        <h2 class="funding-band__title">Running UMC isn't free</h2>
        <p class="funding-band__text">
          Hosting, the database, and image storage are paid out of pocket.
          {{ monthName(target.month) }} has {{ formatUsd(target.covered) }} of
          {{ formatUsd(target.cost) }} covered.
        </p>
      </template>
      <FundingBar
        :covered="target.covered"
        :cost="target.cost"
        :tone="funding.fundedThrough ? 'ok' : 'plain'"
      />
      <div class="funding-band__scale">
        <span>{{ formatUsd(target.covered) }} raised</span>
        <span>{{ formatUsd(target.cost) }} goal</span>
      </div>
    </div>
    <div class="funding-band__actions">
      <AppButton
        v-if="funding.kofiUrl"
        :variant="funding.fundedThrough ? 'default' : 'primary'"
        :href="funding.kofiUrl"
      >
        Support on Ko-fi
      </AppButton>
      <router-link :to="{ name: 'Support' }" class="funding-band__more">
        More information
      </router-link>
    </div>
  </section>
</template>

<script setup>
import { computed } from 'vue'
import { useFunding } from '@/composables/useFunding'
import { monthName, monthLabel, formatUsd } from '@/services/funding'
import FundingBar from '@/components/FundingBar.vue'
import AppButton from '@/components/AppButton.vue'

const { funding } = useFunding()
const target = computed(() => funding.value.target)
</script>

<style scoped>
.funding-band {
  display: flex;
  align-items: center;
  gap: 24px;
  margin-top: 40px;
  padding: 20px 24px;
}

.funding-band__body {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.funding-band__title {
  margin: 0;
  font-family: var(--font-condensed);
  font-size: 20px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.04em;
}

.funding-band__text {
  margin: 0;
  color: var(--tx-2);
  font-size: 14px;
  line-height: 1.5;
}

.funding-band__scale {
  display: flex;
  justify-content: space-between;
  color: var(--tx-2);
  font-family: var(--font-mono);
  font-size: 12px;
}

.funding-band__actions {
  display: flex;
  flex-direction: column;
  align-items: stretch;
  gap: 8px;
  flex: none;
}

.funding-band__more {
  color: var(--tx-2);
  font-size: 12px;
  text-align: center;
}

.funding-band__more:hover {
  color: var(--white);
}

@media (max-width: 719px) {
  .funding-band {
    flex-direction: column;
    align-items: stretch;
  }
}
</style>
