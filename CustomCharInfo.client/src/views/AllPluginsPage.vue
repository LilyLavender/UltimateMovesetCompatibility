<template>
  <PageShell
    title="All plugins"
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

    <SectionHeading title="Dependencies" :count="filteredDependencies.length" />
    <p class="hint">
      Plugins a moveset can depend on. 
    </p>
    <div class="section-actions">
      <AppButton size="sm" icon="mdi-plus" @click="openDependency(null)">Add dependency</AppButton>
    </div>
    <SkeletonTable v-if="loading" :headers="dependencyHeaders.map((h) => h.title)" :rows="4" />
    <TableScroll v-else min-width="820px" class="reveal">
      <v-data-table
        :items="filteredDependencies"
        :headers="dependencyHeaders"
        item-value="dependencyId"
        density="comfortable"
      >
        <template #item.name="{ item }">
          <span class="dependency-name">
            <img v-if="item.logoUrl" :src="item.logoUrl" class="dependency-logo" alt="" />
            <v-icon v-else-if="item.icon" size="18">{{ item.icon }}</v-icon>
            {{ item.name }}
          </span>
        </template>
        <template #item.downloadLink="{ value }">
          <a :href="value" target="_blank" rel="noopener" class="link-cell">{{ value }}</a>
        </template>
        <template #item.pluginName="{ value }">
          <span v-if="value">{{ value }}</span>
          <span v-else class="faint">None</span>
        </template>
        <template #item.actions="{ item }">
          <span class="row-actions">
            <AppButton size="sm" variant="ghost" icon="mdi-pencil" @click="openDependency(item)">
              Edit
            </AppButton>
            <AppButton
              v-if="item.pluginId == null"
              size="sm"
              variant="ghost"
              icon="mdi-link-variant-plus"
              @click="openAttach(item)"
            >
              Attach plugin
            </AppButton>
            <AppButton
              v-else
              size="sm"
              variant="ghost"
              icon="mdi-link-variant-off"
              :busy="busyPluginId === item.pluginId"
              @click="detachPlugin(item.pluginId, item.pluginName)"
            >
              Detach plugin
            </AppButton>
            <AppButton
              size="sm"
              variant="ghost"
              icon="mdi-delete"
              aria-label="Delete dependency"
              @click="confirmDeleteDependency(item)"
            />
          </span>
        </template>
      </v-data-table>
    </TableScroll>

    <SectionHeading title="Plugins" :count="filteredPluginRows.length" />
    <SkeletonTable v-if="loading" :headers="pluginHeaders.map((h) => h.title)" :rows="5" />
    <TableScroll v-else min-width="720px" class="reveal">
      <v-data-table
        :items="filteredPluginRows"
        :headers="pluginHeaders"
        item-value="pluginId"
        density="comfortable"
      >
        <template #item.dependencyName="{ value }">
          <StatusTag v-if="value" variant="ok">{{ value }}</StatusTag>
          <span v-else class="faint">No</span>
        </template>
        <template #item.actions="{ item }">
          <span class="row-actions">
            <AppButton size="sm" variant="ghost" icon="mdi-pencil" @click="openEditPlugin(item)">
              Edit
            </AppButton>
            <AppButton
              v-if="item.movesetId == null && item.dependencyId == null"
              size="sm"
              variant="ghost"
              icon="mdi-link-variant-plus"
              :busy="busyPluginId === item.pluginId"
              @click="makeDependency(item)"
            >
              Make dependency
            </AppButton>
            <AppButton
              v-else-if="item.dependencyId != null"
              size="sm"
              variant="ghost"
              icon="mdi-link-variant-off"
              :busy="busyPluginId === item.pluginId"
              @click="detachPlugin(item.pluginId, item.pluginName)"
            >
              Detach
            </AppButton>
          </span>
        </template>
      </v-data-table>
    </TableScroll>

    <SectionHeading title="Registered versions" :count="filteredVersionRows.length" />
    <SkeletonTable v-if="loading" :headers="headers.map((h) => h.title)" :rows="8" />
    <TableScroll v-else min-width="1100px" class="reveal">
      <v-data-table
        :items="filteredVersionRows"
        :headers="headers"
        item-value="pluginVersionId"
        density="comfortable"
      >
        <template #item.isCurrent="{ value }">
          <StatusTag v-if="value" variant="ok">Current</StatusTag>
          <span v-else class="faint">No</span>
        </template>
        <template #item.hash="{ item }">
          <span class="hash-cell mono" :title="item.hash">
            {{ item.hash.slice(0, 12) }}&hellip;
            <button
              type="button"
              class="copy-btn"
              aria-label="Copy hash"
              @click="copyHash(item.hash)"
            >
              <v-icon size="14">mdi-content-copy</v-icon>
            </button>
          </span>
        </template>
        <template #item.firstCheckedAt="{ item }">
          {{ item.firstCheckedAt ? new Date(item.firstCheckedAt).toLocaleString() : 'Never' }}
        </template>
        <template #item.lastCheckedAt="{ item }">
          {{ item.lastCheckedAt ? new Date(item.lastCheckedAt).toLocaleString() : 'Never' }}
        </template>
        <template #item.actions="{ item }">
          <span class="row-actions">
            <AppButton
              v-if="item.movesetId == null"
              size="sm"
              variant="ghost"
              icon="mdi-pencil"
              @click="openEditVersion(item)"
            >
              Edit
            </AppButton>
            <AppButton
              v-if="canMerge(item)"
              size="sm"
              variant="ghost"
              icon="mdi-call-merge"
              @click="openMerge(item)"
            >
              Merge
            </AppButton>
            <AppButton
              v-if="item.movesetId == null"
              size="sm"
              variant="ghost"
              icon="mdi-delete"
              aria-label="Delete version"
              @click="confirmDelete(item)"
            />
          </span>
        </template>
      </v-data-table>
    </TableScroll>

    <SectionHeading title="Unmatched hashes" :count="filteredUnknownHashes.length" />
    <p class="hint">Hashes people have checked that don't match any registered plugin version.</p>
    <SkeletonTable v-if="loading" :headers="unknownHeaders.map((h) => h.title)" :rows="4" />
    <TableScroll v-else min-width="720px" class="reveal">
      <v-data-table
        :items="filteredUnknownHashes"
        :headers="unknownHeaders"
        item-value="hash"
        density="comfortable"
      >
        <template #item.hash="{ value }">
          <span class="mono">{{ value }}</span>
        </template>
        <template #item.firstCheckedAt="{ item }">
          {{ new Date(item.firstCheckedAt).toLocaleString() }}
        </template>
        <template #item.lastCheckedAt="{ item }">
          {{ new Date(item.lastCheckedAt).toLocaleString() }}
        </template>
      </v-data-table>
    </TableScroll>

    <PluginVersionEditDialog v-model="editVersionOpen" :version="editTarget" @saved="load" />
    <PluginMergeDialog v-model="mergeOpen" :source="editTarget" @merged="load" />
    <PluginEditDialog v-model="editPluginOpen" :plugin="pluginTarget" @saved="load" />
    <DependencyEditDialog v-model="dependencyOpen" :dependency="dependencyTarget" @saved="load" />

    <!-- Attach a standalone plugin to a dependency -->
    <v-dialog v-bind="dialogProps" v-model="attachOpen" max-width="560px">
      <v-card>
        <v-card-title class="dialog-title">Attach a plugin</v-card-title>
        <v-card-text>
          <LabeledField
            :label="`Plugin for ${dependencyTarget?.name ?? ''}`"
            hint="Standalone plugins only. Its versions will identify as this dependency."
          >
            <v-autocomplete
              v-model="attachPluginId"
              :items="standalonePlugins"
              item-title="name"
              item-value="pluginId"
              density="comfortable"
              hide-details
              autofocus
            />
          </LabeledField>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <AppButton variant="ghost" @click="attachOpen = false">Cancel</AppButton>
          <AppButton
            variant="primary"
            icon="mdi-link-variant-plus"
            :busy="attaching"
            :disabled="attachPluginId == null"
            @click="attachPlugin"
          >
            Attach
          </AppButton>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Delete dependency confirmation -->
    <v-dialog v-bind="dialogProps" v-model="deleteDependencyOpen" max-width="480px">
      <v-card>
        <v-card-title class="dialog-title">Delete {{ dependencyTarget?.name }}?</v-card-title>
        <v-card-text v-if="dependencyTarget?.movesetCount">
          {{ dependencyTarget.movesetCount }}
          {{ dependencyTarget.movesetCount === 1 ? 'moveset lists' : 'movesets list' }}
          this dependency, so it can't be deleted. Remove it from them first.
        </v-card-text>
        <v-card-text v-else>
          {{ dependencyTarget?.name }} will be removed and modders can no longer pick it.
          <template v-if="dependencyTarget?.pluginName">
            Its plugin, {{ dependencyTarget.pluginName }}, is kept and becomes standalone.
          </template>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <AppButton variant="ghost" @click="deleteDependencyOpen = false">
            {{ dependencyTarget?.movesetCount ? 'Close' : 'Cancel' }}
          </AppButton>
          <AppButton
            v-if="!dependencyTarget?.movesetCount"
            variant="danger"
            icon="mdi-delete"
            :busy="deleting"
            @click="deleteDependency"
          >
            Delete
          </AppButton>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Delete confirmation -->
    <v-dialog v-bind="dialogProps" v-model="deleteOpen" max-width="480px">
      <v-card>
        <v-card-title class="dialog-title">Delete this version?</v-card-title>
        <v-card-text>
          {{ deleteTarget?.pluginName }} v{{ deleteTarget?.versionLabel }} will be removed and its
          hash will no longer identify anything.
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <AppButton variant="ghost" @click="deleteOpen = false">Cancel</AppButton>
          <AppButton variant="danger" icon="mdi-delete" :busy="deleting" @click="deleteVersion">
            Delete
          </AppButton>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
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
import PluginVersionEditDialog from '@/components/PluginVersionEditDialog.vue'
import PluginMergeDialog from '@/components/PluginMergeDialog.vue'
import PluginEditDialog from '@/components/PluginEditDialog.vue'
import DependencyEditDialog from '@/components/DependencyEditDialog.vue'

const notify = useNotify()
const dialogProps = useDialogProps()

const plugins = ref([])
const unknownHashes = ref([])
const loading = ref(true)
const search = ref('')

const editTarget = ref(null)
const editVersionOpen = ref(false)
const mergeOpen = ref(false)
const deleteTarget = ref(null)
const deleteOpen = ref(false)
const deleting = ref(false)
const dependencies = ref([])
const busyPluginId = ref(null)
const pluginTarget = ref(null)
const editPluginOpen = ref(false)
const dependencyTarget = ref(null)
const dependencyOpen = ref(false)
const deleteDependencyOpen = ref(false)
const attachOpen = ref(false)
const attachPluginId = ref(null)
const attaching = ref(false)

const dependencyHeaders = [
  { title: 'Dependency', key: 'name' },
  { title: 'Download link', key: 'downloadLink', sortable: false },
  { title: 'Plugin', key: 'pluginName' },
  { title: 'Movesets', key: 'movesetCount', align: 'end' },
  { title: '', key: 'actions', sortable: false, align: 'end' },
]

const headers = [
  { title: 'Plugin', key: 'pluginName' },
  { title: 'Attached to', key: 'attachedTo' },
  { title: 'Version', key: 'versionLabel' },
  { title: 'Current', key: 'isCurrent' },
  { title: 'Hash', key: 'hash', sortable: false },
  { title: 'Checks', key: 'checkCount', align: 'end' },
  { title: 'First checked', key: 'firstCheckedAt' },
  { title: 'Last checked', key: 'lastCheckedAt' },
  { title: '', key: 'actions', sortable: false, align: 'end' },
]

const pluginHeaders = [
  { title: 'Plugin', key: 'pluginName' },
  { title: 'Attached to', key: 'attachedTo' },
  { title: 'Versions', key: 'versionCount', align: 'end' },
  { title: 'Dependency', key: 'dependencyName' },
  { title: '', key: 'actions', sortable: false, align: 'end' },
]

const unknownHeaders = [
  { title: 'Hash', key: 'hash' },
  { title: 'Checks', key: 'checkCount', align: 'end' },
  { title: 'First checked', key: 'firstCheckedAt' },
  { title: 'Last checked', key: 'lastCheckedAt' },
]

// One row per plugin by name for actions that apply to the plugin as a whole
const pluginRows = computed(() =>
  plugins.value
    .map((p) => ({
      pluginId: p.pluginId,
      pluginName: p.name,
      movesetId: p.movesetId,
      attachedTo: p.movesetName ?? p.dependencyName ?? 'Other',
      versionCount: p.versions.length,
      dependencyId: p.dependencyId,
      dependencyName: p.dependencyName,
      defaultLearnMoreUrl: p.defaultLearnMoreUrl,
      searchText: p.versions.flatMap((v) => [v.versionLabel, v.hash]),
    }))
    .sort((a, b) => a.pluginName.localeCompare(b.pluginName))
)

// Flatten to one row per version so check counts/dates are visible per-version
const versionRows = computed(() =>
  plugins.value.flatMap((p) =>
    p.versions.map((v) => ({
      pluginVersionId: v.pluginVersionId,
      pluginId: p.pluginId,
      pluginName: p.name,
      movesetId: p.movesetId,
      dependencyId: p.dependencyId,
      attachedTo: p.movesetName ?? p.dependencyName ?? 'Other',
      versionLabel: v.versionLabel,
      hash: v.hash,
      isCurrent: v.isCurrent,
      checkCount: v.checkCount,
      firstCheckedAt: v.firstCheckedAt,
      lastCheckedAt: v.lastCheckedAt,
    }))
  )
)

// Standalone plugin names that appear more than once, the duplicates the merge action exists for.
const duplicateStandaloneNames = computed(() => {
  const counts = new Map()
  for (const p of plugins.value) {
    if (p.movesetId != null || p.dependencyId != null) continue
    const name = p.name.trim().toLowerCase()
    counts.set(name, (counts.get(name) ?? 0) + 1)
  }
  return new Set([...counts].filter(([, n]) => n > 1).map(([name]) => name))
})

function canMerge(row) {
  return (
    row.movesetId == null &&
    row.dependencyId == null &&
    duplicateStandaloneNames.value.has(row.pluginName.trim().toLowerCase())
  )
}

const query = computed(() => (search.value ?? '').trim().toLowerCase())

function matchesSearch(fields) {
  if (!query.value) return true
  return fields.some((f) => (f ?? '').toLowerCase().includes(query.value))
}

const filteredPluginRows = computed(() =>
  pluginRows.value.filter((r) => matchesSearch([r.pluginName, r.attachedTo, ...r.searchText]))
)

const filteredDependencies = computed(() =>
  dependencies.value.filter((d) => matchesSearch([d.name, d.downloadLink, d.pluginName]))
)

const filteredVersionRows = computed(() =>
  versionRows.value.filter((r) =>
    matchesSearch([r.pluginName, r.attachedTo, r.versionLabel, r.hash])
  )
)

const filteredUnknownHashes = computed(() =>
  unknownHashes.value.filter((u) => matchesSearch([u.hash]))
)

async function load() {
  try {
    const [pluginsRes, unknownRes, dependenciesRes] = await Promise.all([
      api.get('/plugins/all'),
      api.get('/plugins/unknown-hashes'),
      api.get('/admin/dependencies'),
    ])
    plugins.value = pluginsRes.data
    unknownHashes.value = unknownRes.data
    dependencies.value = dependenciesRes.data
  } catch (err) {
    notify.error('Failed to load plugins.', err)
  } finally {
    loading.value = false
  }
}

const standalonePlugins = computed(() =>
  plugins.value
    .filter((p) => p.movesetId == null && p.dependencyId == null)
    .sort((a, b) => a.name.localeCompare(b.name))
)

function openEditPlugin(row) {
  pluginTarget.value = row
  editPluginOpen.value = true
}

function openDependency(dependency) {
  dependencyTarget.value = dependency
  dependencyOpen.value = true
}

function openAttach(dependency) {
  dependencyTarget.value = dependency
  attachPluginId.value = null
  attachOpen.value = true
}

function confirmDeleteDependency(dependency) {
  dependencyTarget.value = dependency
  deleteDependencyOpen.value = true
}

async function makeDependency(row) {
  busyPluginId.value = row.pluginId
  try {
    await api.post(`/plugins/${row.pluginId}/attach-dependency`, {})
    notify.success(`${row.pluginName} is now a dependency.`)
  } catch (err) {
    notify.error(`Could not make ${row.pluginName} a dependency.`, err)
  } finally {
    busyPluginId.value = null
    await load()
  }
}

async function attachPlugin() {
  attaching.value = true
  try {
    await api.post(`/plugins/${attachPluginId.value}/attach-dependency`, {
      dependencyId: dependencyTarget.value.dependencyId,
    })
    notify.success(`Plugin attached to ${dependencyTarget.value.name}.`)
    attachOpen.value = false
    await load()
  } catch (err) {
    notify.error('Could not attach the plugin.', err)
  } finally {
    attaching.value = false
  }
}

async function detachPlugin(pluginId, pluginName) {
  busyPluginId.value = pluginId
  try {
    await api.post(`/plugins/${pluginId}/detach-dependency`)
    notify.success(`${pluginName} is standalone again.`)
  } catch (err) {
    notify.error(`Could not detach ${pluginName}.`, err)
  } finally {
    busyPluginId.value = null
    await load()
  }
}

async function deleteDependency() {
  const dependency = dependencyTarget.value
  if (!dependency) return
  deleting.value = true
  try {
    await api.delete(`/admin/dependencies/${dependency.dependencyId}`)
    notify.success('Dependency deleted.')
    deleteDependencyOpen.value = false
    await load()
  } catch (err) {
    notify.error('Could not delete the dependency.', err)
  } finally {
    deleting.value = false
  }
}

function openMerge(row) {
  editTarget.value = row
  mergeOpen.value = true
}

function openEditVersion(row) {
  editTarget.value = row
  editVersionOpen.value = true
}

function confirmDelete(row) {
  deleteTarget.value = row
  deleteOpen.value = true
}

async function deleteVersion() {
  const row = deleteTarget.value
  if (!row) return
  deleting.value = true
  try {
    await api.delete(`/plugins/${row.pluginId}/versions/${row.pluginVersionId}`)
    notify.success('Version deleted.')
    deleteOpen.value = false
    await load()
  } catch (err) {
    notify.error('Could not delete the version.', err)
  } finally {
    deleting.value = false
  }
}

async function copyHash(hash) {
  try {
    await navigator.clipboard.writeText(hash)
    notify.info('Hash copied.')
  } catch {
    notify.warning('Could not copy to the clipboard.')
  }
}

onMounted(load)
</script>

<style scoped>
.dependency-name {
  display: inline-flex;
  align-items: center;
  gap: 8px;
}

.dependency-logo {
  width: 18px;
  height: 18px;
  object-fit: contain;
}

.search-field {
  max-width: 480px;
}

.hint {
  margin: -6px 0 12px;
  color: var(--tx-3);
  font-size: 13px;
}

.section-actions {
  margin-bottom: 12px;
}

.link-cell {
  color: var(--tx-2);
  word-break: break-all;
}

.hash-cell {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  color: var(--tx-2);
  white-space: nowrap;
}

.copy-btn {
  display: inline-flex;
  padding: 2px;
  border: 0;
  background: none;
  color: var(--tx-2);
  cursor: pointer;
}

.copy-btn:hover {
  color: var(--white);
}

.row-actions {
  display: inline-flex;
  gap: 4px;
  white-space: nowrap;
}

.dialog-title {
  font-family: var(--font-condensed);
  font-weight: 700;
  text-transform: uppercase;
}
</style>
