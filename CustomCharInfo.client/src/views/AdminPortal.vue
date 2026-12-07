<template>
  <PageShell title="Admin portal">
    <template #subnav>
      <nav class="jump" aria-label="Sections of this page">
        <button
          v-for="name in sectionNames"
          :key="name"
          type="button"
          class="jump__item"
          @click="scrollToSection(name)"
        >
          {{ name }}
        </button>
      </nav>
    </template>

    <template v-for="group in adminTiles" :key="group.group">
      <SectionHeading :id="sectionId(group.group)" :title="group.group" class="jump-target" />
      <div class="tiles">
        <ToolTile
          v-for="tile in group.items"
          :key="tile.label"
          :to="tile.to"
          :icon="tile.icon"
          :label="tile.label"
          :description="tile.description"
          :badge="badgeCounts[tile.badge] || ''"
          :badge-tone="badgeTones[tile.badge]"
        />
      </div>
    </template>

    <SectionHeading
      :id="sectionId(NOTIFICATIONS)"
      class="jump-target"
      :title="NOTIFICATIONS"
      :to="{ name: 'AdminAccepter' }"
      link-label="Action log manager"
    />
    <section class="panel">
      <ActionLogList view-all />
    </section>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { AcceptanceState, ItemType, PENDING_ADMIN_STATES, KofiStatus } from '@/globals'
import { adminTiles } from '@/navigation'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import ToolTile from '@/components/ToolTile.vue'
import ActionLogList from '@/components/ActionLogList.vue'

const NOTIFICATIONS = 'Notifications'
const sectionNames = [...adminTiles.map((group) => group.group), NOTIFICATIONS]
const sectionId = (name) => `admin-${name.toLowerCase().replace(/s+/g, '-')}`

const scrollToSection = (name) => {
  const reduced = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  document
    .getElementById(sectionId(name))
    ?.scrollIntoView({ behavior: reduced ? 'auto' : 'smooth', block: 'start' })
}

const pendingAdminCount = ref(0)
const pendingKofiCount = ref(0)
const anyPendingAdminHard = ref(false)

// Keyed by badge in navigation.js
const badgeCounts = computed(() => ({
  pendingAdmin: pendingAdminCount.value,
  pendingKofi: pendingKofiCount.value,
}))

const badgeTones = computed(() => ({
  pendingAdmin: anyPendingAdminHard.value ? 'admin' : 'admin-soft',
}))

onMounted(async () => {
  try {
    const res = await api.get('/kofi/admin/payments', { params: { status: KofiStatus.Pending } })
    pendingKofiCount.value = res.data.length
  } catch {
    pendingKofiCount.value = 0
  }
})

// The badge on the action log manager tile: items whose newest log is waiting on an admin.
onMounted(async () => {
  try {
    const res = await api.get('/logs/latest', {
      params: {
        acceptanceStates: PENDING_ADMIN_STATES,
        itemTypes: Object.values(ItemType),
        viewAll: true,
      },
    })
    pendingAdminCount.value = res.data.length
    anyPendingAdminHard.value = res.data.some(
      (row) => row.acceptanceStateId === AcceptanceState.PendingAdminHard
    )
  } catch {
    pendingAdminCount.value = 0
  }
})
</script>

<style scoped>
.jump {
  display: flex;
  margin: 22px 0 0;
  border-bottom: 1px solid var(--line-2);
  overflow-x: auto;
  scrollbar-width: none;
}

.jump::-webkit-scrollbar {
  display: none;
}

.jump__item {
  padding: 9px 16px;
  margin-bottom: -1px;
  border: 1px solid transparent;
  border-bottom: 0;
  background: none;
  color: var(--tx-2);
  font: inherit;
  font-size: 14px;
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition: color var(--dur-fast) var(--ease);
}

.jump__item:hover {
  color: var(--white);
  border-color: var(--line-2);
}

.jump-target {
  scroll-margin-top: 16px;
}

@media (max-width: 599px) {
  .jump__item {
    padding: 8px 12px;
    font-size: 13px;
  }
}

.tiles {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 12px;
}

@media (max-width: 959px) {
  .tiles {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 599px) {
  .tiles {
    grid-template-columns: 1fr;
  }
}
</style>
