<template>
  <PageShell
    title="All users"
    tier="wide"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
  >
    <LabeledField label="Search" class="search-field">
      <v-text-field
        v-model="search"
        placeholder="Search..."
        density="compact"
        hide-details
        clearable
        prepend-inner-icon="mdi-magnify"
      />
    </LabeledField>

    <SectionHeading title="Full users" :count="filteredBoth.length" />
    <SkeletonTable
      v-if="loading"
      :headers="['Username', 'Email', 'Modder', 'Last active']"
      :rows="6"
    />
    <TableScroll v-else min-width="1200px" class="reveal">
      <v-data-table
        :items="filteredBoth"
        :headers="bothHeaders"
        item-key="user.id"
        density="comfortable"
      >
        <template #item.user.id="{ value }">
          <span class="clamp mono" :title="value">{{ value }}</span>
        </template>
        <template #item.user.email="{ value }">
          <span class="clamp" :title="value">{{ value }}</span>
        </template>
        <template #item.modder.bio="{ value }">
          <span class="clamp" :title="value">{{ value }}</span>
        </template>
        <template #item.user.userTypeId="{ value }">
          <StatusTag :variant="roleTone(value)">{{ roleName(value) }}</StatusTag>
        </template>
      </v-data-table>
    </TableScroll>

    <SectionHeading title="Users without a modder profile" :count="filteredUsers.length" />
    <SkeletonTable v-if="loading" :headers="['Username', 'Email', 'Last active']" :rows="4" />
    <TableScroll v-else min-width="900px" class="reveal">
      <v-data-table
        :items="filteredUsers"
        :headers="userHeaders"
        item-key="id"
        density="comfortable"
      >
        <template #item.id="{ value }">
          <span class="clamp mono" :title="value">{{ value }}</span>
        </template>
        <template #item.email="{ value }">
          <span class="clamp" :title="value">{{ value }}</span>
        </template>
        <template #item.userTypeId="{ value }">
          <StatusTag :variant="roleTone(value)">{{ roleName(value) }}</StatusTag>
        </template>
      </v-data-table>
    </TableScroll>

    <SectionHeading title="Pending modder applications" :count="filteredModders.length" />
    <SkeletonTable v-if="loading" :headers="['Name', 'Bio', 'GameBanana']" :rows="3" />
    <TableScroll v-else min-width="900px" class="reveal">
      <v-data-table
        :items="filteredModders"
        :headers="modderHeaders"
        item-key="modderId"
        density="comfortable"
      >
        <template #item.bio="{ value }">
          <span class="clamp" :title="value">{{ value }}</span>
        </template>
      </v-data-table>
    </TableScroll>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import api from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { UserType, USER_TYPE_NAMES } from '@/globals'
import { isSuperAdmin } from '@/navigation'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import LabeledField from '@/components/LabeledField.vue'
import StatusTag from '@/components/StatusTag.vue'
import TableScroll from '@/components/TableScroll.vue'
import SkeletonTable from '@/components/SkeletonTable.vue'

const onlyUsers = ref([])
const onlyModders = ref([])
const inBoth = ref([])
const loading = ref(true)
const search = ref('')

const authStore = useAuthStore()
const canSeePii = computed(() => isSuperAdmin(authStore.user))

const roleName = (id) => USER_TYPE_NAMES[id] ?? id
const roleTone = (id) => (id >= UserType.Admin ? 'info' : id === UserType.Modder ? 'ok' : 'neutral')

// Table headers
const userHeaders = computed(() => [
  { title: 'ID', key: 'id' },
  { title: 'Username', key: 'userName' },
  ...(canSeePii.value ? [{ title: 'Email', key: 'email' }] : []),
  { title: 'Role', key: 'userTypeId' },
  { title: 'Last active', key: 'lastActiveAt' },
  ...(canSeePii.value ? [{ title: 'Last IP', key: 'lastIp' }] : []),
  { title: 'IPs', key: 'ipCount', align: 'end' },
])

const modderHeaders = [
  { title: 'Modder ID', key: 'modderId' },
  { title: 'Name', key: 'name' },
  { title: 'Bio', key: 'bio' },
  { title: 'GameBanana ID', key: 'gamebananaId' },
  { title: 'Discord', key: 'discordUsername' },
]

const bothHeaders = computed(() => [
  { title: 'User ID', key: 'user.id' },
  { title: 'Username', key: 'user.userName' },
  ...(canSeePii.value ? [{ title: 'Email', key: 'user.email' }] : []),
  { title: 'Role', key: 'user.userTypeId' },
  { title: 'Modder ID', key: 'user.modderId' },
  { title: 'Modder name', key: 'modder.name' },
  { title: 'Bio', key: 'modder.bio' },
  { title: 'GameBanana ID', key: 'modder.gamebananaId' },
  { title: 'Discord', key: 'modder.discordUsername' },
  { title: 'Last active', key: 'user.lastActiveAt' },
  ...(canSeePii.value ? [{ title: 'Last IP', key: 'user.lastIp' }] : []),
  { title: 'IPs', key: 'user.ipCount', align: 'end' },
])

const query = computed(() => (search.value ?? '').trim().toLowerCase())

function matchesSearch(fields) {
  if (!query.value) return true
  return fields.some((f) =>
    String(f ?? '')
      .toLowerCase()
      .includes(query.value)
  )
}

const userFields = (u) => [u.id, u.userName, ...(canSeePii.value ? [u.email] : [])]
const modderFields = (m) => [m.modderId, m.name, m.discordUsername, m.gamebananaId]

const filteredBoth = computed(() =>
  inBoth.value.filter((row) =>
    matchesSearch([...userFields(row.user), ...modderFields(row.modder)])
  )
)
const filteredUsers = computed(() => onlyUsers.value.filter((u) => matchesSearch(userFields(u))))
const filteredModders = computed(() =>
  onlyModders.value.filter((m) => matchesSearch(modderFields(m)))
)

// Fetch all users on mount
onMounted(async () => {
  try {
    const res = await api.get('/users')
    onlyUsers.value = res.data.onlyUsers
    onlyModders.value = res.data.onlyModders
    inBoth.value = res.data.inBoth
  } catch (err) {
    console.error('Failed to fetch users:', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.search-field {
  max-width: 480px;
}

.clamp {
  display: inline-block;
  max-width: 220px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  vertical-align: bottom;
}

.clamp.mono {
  max-width: 120px;
  font-size: 12px;
}
</style>
