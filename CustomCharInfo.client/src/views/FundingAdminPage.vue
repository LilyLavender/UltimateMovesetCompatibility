<template>
  <PageShell
    title="Funding"
    tier="wide"
    :back-to="{ name: 'AdminPortal' }"
    back-label="Admin portal"
    lede="Set what UMC costs each month and record what comes in. Money pays the start month first, then each month after it in order. Visitors only ever see totals."
  >
    <div class="pair">
      <div class="pair__col">
        <!-- Monthly cost -->
        <SectionHeading title="Monthly cost" />
        <section class="panel form-row">
          <LabeledField label="From month" required hint="As YYYY-MM." class="form-row__month">
            <v-text-field
              v-model="costForm.month"
              placeholder="2026-12"
              class="mono-input"
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <LabeledField label="Cost per month (USD)" required class="form-row__amount">
            <v-text-field
              v-model="costForm.amount"
              type="number"
              min="0"
              step="0.01"
              prefix="$"
              class="mono-input"
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <AppButton icon="mdi-plus" :busy="savingCost" @click="saveCost">
            Change cost from this month
          </AppButton>
        </section>
        <Skeleton v-if="loading" variant="text" :count="3" />
        <p v-else-if="!costs.length" class="muted table-note">No monthly cost set yet.</p>
        <TableScroll v-else class="reveal" min-width="420px">
          <v-table density="comfortable">
            <thead>
              <tr>
                <th>From</th>
                <th>Cost per month</th>
                <th class="text-right"></th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="cost in costs" :key="cost.fundingMonthlyCostId">
                <td>{{ monthLabel(cost.effectiveMonth) }}</td>
                <td class="mono">{{ formatUsd(cost.amountUsd) }}</td>
                <td class="text-right">
                  <AppButton
                    variant="danger"
                    size="sm"
                    icon="mdi-delete"
                    aria-label="Delete this cost"
                    @click="askDeleteCost(cost)"
                  />
                </td>
              </tr>
            </tbody>
          </v-table>
        </TableScroll>
      </div>
      <div class="pair__col">
        <!-- Settings -->
        <SectionHeading title="Settings" />
        <section class="panel form-row">
          <LabeledField
            label="Start month"
            hint="As YYYY-MM. Leave empty to turn funding off everywhere."
            class="form-row__month"
          >
            <v-text-field
              v-model="settings.startMonth"
              placeholder="2026-12"
              class="mono-input"
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <LabeledField label="Ko-fi link" class="form-row__wide">
            <v-text-field
              v-model="settings.kofiUrl"
              placeholder="https://ko-fi.com/..."
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <AppButton
            variant="primary"
            icon="mdi-check"
            :busy="savingSettings"
            @click="saveSettings"
          >
            Save settings
          </AppButton>
        </section>
      </div>
    </div>

    <div class="pair">
      <div class="pair__col">
        <!-- Entries -->
        <SectionHeading title="Money received" :count="entries.length" />
        <section class="panel form-row">
          <LabeledField label="Received on" required class="form-row__date">
            <v-text-field
              v-model="entryForm.receivedOn"
              type="date"
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <LabeledField label="Amount (USD)" required class="form-row__amount">
            <v-text-field
              v-model="entryForm.amount"
              type="number"
              min="0"
              step="0.01"
              prefix="$"
              class="mono-input"
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <LabeledField label="Note" hint="Only admins see this." class="form-row__wide">
            <v-text-field
              v-model="entryForm.note"
              maxlength="255"
              density="comfortable"
              hide-details
            />
          </LabeledField>
          <AppButton
            variant="primary"
            :icon="editingId ? 'mdi-check' : 'mdi-plus'"
            :busy="savingEntry"
            @click="saveEntry"
          >
            {{ editingId ? 'Save entry' : 'Add entry' }}
          </AppButton>
          <AppButton v-if="editingId" variant="ghost" @click="resetEntryForm">Cancel</AppButton>
        </section>
        <Skeleton v-if="loading" variant="text" :count="3" />
        <p v-else-if="!entries.length" class="muted table-note">Nothing recorded yet.</p>
        <template v-else>
          <TableScroll class="reveal" min-width="640px">
            <v-table density="comfortable">
              <thead>
                <tr>
                  <th>Received</th>
                  <th>Amount</th>
                  <th>Note</th>
                  <th>Source</th>
                  <th class="text-right"></th>
                </tr>
              </thead>
              <tbody>
                <tr
                  v-for="entry in entries"
                  :key="entry.fundingEntryId"
                  :class="{ 'row--editing': entry.fundingEntryId === editingId }"
                >
                  <td>{{ formatDate(entry.receivedOn) }}</td>
                  <td class="mono">{{ formatUsd(entry.amountUsd) }}</td>
                  <td class="muted">{{ entry.note }}</td>
                  <td>{{ FUNDING_SOURCE_NAMES[entry.source] ?? '' }}</td>
                  <td class="text-right row-actions">
                    <AppButton
                      variant="ghost"
                      size="sm"
                      icon="mdi-pencil"
                      aria-label="Edit this entry"
                      @click="editEntry(entry)"
                    />
                    <AppButton
                      variant="danger"
                      size="sm"
                      icon="mdi-delete"
                      aria-label="Delete this entry"
                      @click="askDeleteEntry(entry)"
                    />
                  </td>
                </tr>
              </tbody>
            </v-table>
          </TableScroll>
        </template>
      </div>
      <div class="pair__col">
        <!-- Ko-fi inbox -->
        <SectionHeading title="From Ko-fi" />
        <KofiInbox ref="kofiInbox" @changed="reload" />
      </div>
    </div>

    <!-- Supporter badges -->
    <SectionHeading title="Supporters" :count="supporters.length" />
    <section class="panel form-row">
      <LabeledField
        label="Modder profile"
        hint="Gives the profile a Supporter badge."
        class="form-row__wide"
      >
        <v-autocomplete
          v-model="supporterToAdd"
          :items="supporterCandidates"
          item-title="name"
          item-value="modderId"
          placeholder="Search by name"
          density="comfortable"
          hide-details
          clearable
        />
      </LabeledField>
      <AppButton
        icon="mdi-heart-plus"
        :busy="savingSupporter"
        :disabled="!supporterToAdd"
        @click="addSupporter"
      >
        Add supporter
      </AppButton>
    </section>
    <Skeleton v-if="loading" variant="text" :count="2" />
    <p v-else-if="!supporters.length" class="muted table-note">No profile has the badge yet.</p>
    <ul v-else class="supporters reveal">
      <li v-for="modder in supporters" :key="modder.modderId" class="supporters__item">
        <router-link :to="{ name: 'ModderDetail', params: { id: modder.modderId } }">
          {{ modder.name }}
        </router-link>
        <AppButton
          variant="ghost"
          size="sm"
          icon="mdi-close"
          :aria-label="`Remove the badge from ${modder.name}`"
          @click="setSupporter(modder.modderId, false)"
        />
      </li>
    </ul>

    <!-- Public readout -->
    <SectionHeading title="What visitors see" />
    <template v-if="funding">
      <FundingBand class="readout-band" />
      <FundingMonthsTable :months="funding.months" />
    </template>
    <p v-else class="muted table-note">
      Funding is off. It shows once a start month and a monthly cost are set.
    </p>

    <v-dialog v-bind="dialogProps" v-model="deleteOpen" max-width="480px">
      <v-card>
        <v-card-title class="dialog-title">Delete {{ deleteTarget?.label }}?</v-card-title>
        <v-card-text>{{ deleteTarget?.detail }}</v-card-text>
        <v-card-actions>
          <v-spacer />
          <AppButton variant="ghost" @click="deleteOpen = false">Cancel</AppButton>
          <AppButton variant="danger" icon="mdi-delete" :busy="deleting" @click="confirmDelete">
            Delete
          </AppButton>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </PageShell>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { format } from 'date-fns'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { useFunding } from '@/composables/useFunding'
import { useDialogProps } from '@/composables/useDialogProps'
import { FUNDING_SOURCE_NAMES } from '@/globals'
import { dateOnlyStringToLocalDate, localDateToDateOnlyString } from '@/services/dateOnly'
import {
  monthLabel,
  formatUsd,
  monthInputToDateOnly,
  dateOnlyToMonthInput,
} from '@/services/funding'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import TableScroll from '@/components/TableScroll.vue'
import Skeleton from '@/components/Skeleton.vue'
import FundingBand from '@/components/FundingBand.vue'
import KofiInbox from '@/components/KofiInbox.vue'
import FundingMonthsTable from '@/components/FundingMonthsTable.vue'

const notify = useNotify()
const dialogProps = useDialogProps()
const { funding, refresh } = useFunding()

const loading = ref(true)
const kofiInbox = ref(null)
const settings = ref({ startMonth: '', kofiUrl: '' })
const costs = ref([])
const entries = ref([])

const today = () => localDateToDateOnlyString(new Date())
const formatDate = (dateOnly) => format(dateOnlyStringToLocalDate(dateOnly), 'PP')

const readAmount = (text) => {
  const value = Number(text)
  return text !== '' && text != null && value > 0 ? value : null
}

const modders = ref([])
const supporterToAdd = ref(null)
const savingSupporter = ref(false)
const byName = (a, b) => (a.name ?? '').localeCompare(b.name ?? '')
const supporters = computed(() => modders.value.filter((m) => m.isSupporter).sort(byName))
const supporterCandidates = computed(() => modders.value.filter((m) => !m.isSupporter).sort(byName))

const setSupporter = async (modderId, isSupporter) => {
  savingSupporter.value = true
  try {
    await api.put(`/funding/admin/supporters/${modderId}`, { isSupporter })
    const modder = modders.value.find((m) => m.modderId === modderId)
    if (modder) modder.isSupporter = isSupporter
    notify.success(isSupporter ? 'Supporter badge added.' : 'Supporter badge removed.')
  } catch (err) {
    notify.error('Could not change the supporter badge.', err)
  } finally {
    savingSupporter.value = false
  }
}

const addSupporter = async () => {
  await setSupporter(supporterToAdd.value, true)
  supporterToAdd.value = null
}

const loadAll = async () => {
  const [settingsRes, costsRes, entriesRes] = await Promise.all([
    api.get('/funding/admin/settings'),
    api.get('/funding/admin/costs'),
    api.get('/funding/admin/entries'),
  ])
  settings.value = {
    startMonth: dateOnlyToMonthInput(settingsRes.data.startMonth),
    kofiUrl: settingsRes.data.kofiUrl ?? '',
  }
  costs.value = costsRes.data
  entries.value = entriesRes.data
}

const reload = async () => {
  await loadAll()
  await refresh()
}

// Settings
const savingSettings = ref(false)
const saveSettings = async () => {
  const typed = (settings.value.startMonth ?? '').trim()
  const startMonth = typed ? monthInputToDateOnly(typed) : null
  if (typed && !startMonth) {
    notify.error('Write the start month as YYYY-MM, like 2026-12.')
    return
  }
  savingSettings.value = true
  try {
    await api.put('/funding/admin/settings', { startMonth, kofiUrl: settings.value.kofiUrl })
    await reload()
    notify.success('Funding settings saved.')
  } catch (err) {
    notify.error('Could not save the funding settings.', err)
  } finally {
    savingSettings.value = false
  }
}

// Costs
const costForm = ref({ month: '', amount: '' })
const savingCost = ref(false)
const saveCost = async () => {
  const effectiveMonth = monthInputToDateOnly(costForm.value.month)
  const amountUsd = readAmount(costForm.value.amount)
  if (!effectiveMonth || amountUsd == null) {
    notify.error('Give a month as YYYY-MM and a cost above zero.')
    return
  }
  savingCost.value = true
  try {
    await api.post('/funding/admin/costs', { effectiveMonth, amountUsd })
    costForm.value = { month: '', amount: '' }
    await reload()
    notify.success('Monthly cost saved.')
  } catch (err) {
    notify.error('Could not save the monthly cost.', err)
  } finally {
    savingCost.value = false
  }
}

// Entries
const emptyEntry = () => ({ receivedOn: today(), amount: '', note: '' })
const entryForm = ref(emptyEntry())
const editingId = ref(null)
const savingEntry = ref(false)

const resetEntryForm = () => {
  entryForm.value = emptyEntry()
  editingId.value = null
}

const editEntry = (entry) => {
  editingId.value = entry.fundingEntryId
  entryForm.value = {
    receivedOn: entry.receivedOn,
    amount: String(entry.amountUsd),
    note: entry.note ?? '',
  }
}

const saveEntry = async () => {
  const amountUsd = readAmount(entryForm.value.amount)
  if (!entryForm.value.receivedOn || amountUsd == null) {
    notify.error('Give the date it was received and an amount above zero.')
    return
  }
  const body = { receivedOn: entryForm.value.receivedOn, amountUsd, note: entryForm.value.note }
  savingEntry.value = true
  try {
    if (editingId.value) await api.put(`/funding/admin/entries/${editingId.value}`, body)
    else await api.post('/funding/admin/entries', body)
    resetEntryForm()
    await reload()
    notify.success('Entry saved.')
  } catch (err) {
    notify.error('Could not save the entry.', err)
  } finally {
    savingEntry.value = false
  }
}

const deleteOpen = ref(false)
const deleteTarget = ref(null)
const deleting = ref(false)

const askDeleteCost = (cost) => {
  deleteTarget.value = {
    url: `/funding/admin/costs/${cost.fundingMonthlyCostId}`,
    label: `the cost from ${monthLabel(cost.effectiveMonth)}`,
    detail: 'Months from then on fall back to the cost set before it.',
  }
  deleteOpen.value = true
}

const askDeleteEntry = (entry) => {
  deleteTarget.value = {
    url: `/funding/admin/entries/${entry.fundingEntryId}`,
    label: `the ${formatUsd(entry.amountUsd)} entry`,
    detail:
      `Received ${formatDate(entry.receivedOn)}. The totals visitors see drop by that amount.` +
      (entry.kofiPaymentId ? ' Its Ko-fi payment goes back to the inbox.' : ''),
  }
  deleteOpen.value = true
}

const confirmDelete = async () => {
  deleting.value = true
  try {
    await api.delete(deleteTarget.value.url)
    deleteOpen.value = false
    if (editingId.value) resetEntryForm()
    await reload()
    await kofiInbox.value?.reload()
    notify.success('Deleted.')
  } catch (err) {
    notify.error('Could not delete it.', err)
  } finally {
    deleting.value = false
  }
}

onMounted(async () => {
  try {
    await loadAll()
    modders.value = (await api.get('/modders')).data
  } catch (err) {
    notify.error('Failed to load funding.', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.pair {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0 32px;
  align-items: start;
}

@media (max-width: 1199px) {
  .pair {
    grid-template-columns: minmax(0, 1fr);
  }
}

.form-row {
  display: flex;
  align-items: flex-start;
  flex-wrap: wrap;
  gap: 12px 16px;
  margin-bottom: 16px;
}

.form-row > .btn {
  margin-top: 26px;
}

.form-row__month,
.form-row__amount,
.form-row__date {
  flex: 0 0 200px;
}

.form-row__wide {
  flex: 1;
  min-width: 240px;
}

.mono-input :deep(input),
.mono-input :deep(.v-text-field__prefix__text) {
  font-family: var(--font-mono);
}

.table-note {
  margin: 0 0 12px;
  font-size: 14px;
}

.row-actions {
  white-space: nowrap;
}

.row-actions .btn + .btn {
  margin-left: 6px;
}

.supporters {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin: 0 0 16px;
  padding: 0;
  list-style: none;
}

.supporters__item {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 4px 4px 12px;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.row--editing td {
  background: var(--panel-2);
}

.panel.readout-band {
  margin: 0 0 16px;
}

.dialog-title {
  font-family: var(--font-condensed);
  font-weight: 700;
  text-transform: uppercase;
}
</style>
