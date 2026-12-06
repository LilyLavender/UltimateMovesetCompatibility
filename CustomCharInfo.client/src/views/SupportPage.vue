<template>
  <PageShell title="Support UMC" tier="narrow">
    <div class="prose">
      <p>
        UMC is free to use and doesn't have ads. The server, database, and image storage cost money every month, so your donation helps keep UMC running.
      </p>
    </div>

    <Skeleton v-if="!loaded" variant="card" width="100%" height="180px" />
    <template v-else-if="funding">
      <section class="panel month-panel reveal">
        <div class="month-panel__head">
          <h2 class="month-panel__title">{{ monthLabel(target.month) }}</h2>
          <span class="mono">{{ formatUsd(target.covered) }} of {{ formatUsd(target.cost) }}</span>
        </div>
        <FundingBar
          class="month-panel__bar"
          :covered="target.covered"
          :cost="target.cost"
          :tone="funding.fundedThrough ? 'ok' : 'plain'"
        />
        <p class="month-panel__note">
          <template v-if="funding.fundedThrough">
            Funded through {{ monthLabel(funding.fundedThrough) }}, thank you.
          </template>
          {{ formatUsd(target.cost - target.covered) }} to go for {{ monthName(target.month) }}.
          Anything past the goal carries into {{ monthName(nextMonth(target.month)) }}.
        </p>
        <AppButton
          v-if="funding.kofiUrl"
          variant="primary"
          :href="funding.kofiUrl"
          class="month-panel__button"
        >
          Support on Ko-fi
        </AppButton>
      </section>

      <SectionHeading title="Month by month" />
      <FundingMonthsTable class="reveal" :months="funding.months" :limit="5" />

      <SectionHeading title="Supporter badge" />
      <div class="prose">
        <p>
          If you have a modder profile on UMC, supporting on Ko-fi can earn you a Supporter badge as a thank you.
          The badge is optional, if you've supported, DM Lily or include a request in your donation to have it turned on.
          Otherwise, donor names are not shown anywhere on UMC.
        </p>
      </div>
    </template>
  </PageShell>
</template>

<script setup>
import { computed } from 'vue'
import { useFunding } from '@/composables/useFunding'
import { monthName, monthLabel, nextMonth, formatUsd } from '@/services/funding'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import Skeleton from '@/components/Skeleton.vue'
import AppButton from '@/components/AppButton.vue'
import FundingBar from '@/components/FundingBar.vue'
import FundingMonthsTable from '@/components/FundingMonthsTable.vue'

const { funding, loaded } = useFunding()
const target = computed(() => funding.value.target)
</script>

<style scoped>
.month-panel {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-top: 20px;
  padding: 24px;
}

.month-panel__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 16px;
  font-size: 14px;
}

.month-panel__title {
  margin: 0;
  font-family: var(--font-condensed);
  font-size: 22px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.04em;
}

.month-panel__bar {
  --bar-height: 12px;
}

.month-panel__note {
  margin: 0;
  color: var(--tx-2);
  font-size: 13px;
}

.month-panel__button {
  align-self: flex-start;
}

.totals-note {
  margin: 16px 0 0;
  color: var(--tx-2);
  font-size: 12px;
  line-height: 1.5;
}
</style>
