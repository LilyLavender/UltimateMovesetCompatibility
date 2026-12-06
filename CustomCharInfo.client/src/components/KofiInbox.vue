<template>
  <div class="kofi-inbox">
    <div class="kofi-inbox__bar">
      <p class="kofi-inbox__hint">
        Payments Ko-fi has reported.
      </p>
      <v-checkbox v-model="showHandled" label="Show counted and dismissed" hide-details />
    </div>

    <Skeleton v-if="loading" variant="text" :count="3" />
    <p v-else-if="!shown.length" class="muted kofi-inbox__empty">
      {{ showHandled ? 'Ko-fi has not reported any payments.' : 'No payments waiting.' }}
    </p>
    <TableScroll v-else class="reveal" min-width="860px">
      <v-table density="comfortable">
        <thead>
          <tr>
            <th>Date</th>
            <th>Type</th>
            <th>From</th>
            <th>Message</th>
            <th>Amount</th>
            <th class="text-right"></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="payment in shown" :key="payment.kofiPaymentId">
            <td class="kofi-inbox__date">{{ formatDate(payment.timestamp) }}</td>
            <td>{{ payment.type }}</td>
            <td>{{ payment.fromName }}</td>
            <td class="muted kofi-inbox__message">{{ payment.message }}</td>
            <td class="mono kofi-inbox__amount">{{ amountText(payment) }}</td>
            <td class="text-right kofi-inbox__actions">
              <template v-if="payment.status === KofiStatus.Pending">
                <AppButton
                  variant="primary"
                  size="sm"
                  icon="mdi-check"
                  :busy="busyId === payment.kofiPaymentId"
                  @click="count(payment)"
                >
                  Count
                </AppButton>
                <AppButton
                  variant="ghost"
                  size="sm"
                  :disabled="busyId === payment.kofiPaymentId"
                  @click="act(payment, 'dismiss')"
                >
                  Dismiss
                </AppButton>
              </template>
              <template v-else>
                <StatusTag :variant="payment.status === KofiStatus.Counted ? 'ok' : 'neutral'">
                  {{ KOFI_STATUS_NAMES[payment.status] }}
                </StatusTag>
                <AppButton
                  variant="ghost"
                  size="sm"
                  icon="mdi-undo"
                  :busy="busyId === payment.kofiPaymentId"
                  @click="act(payment, 'reopen')"
                >
                  Reopen
                </AppButton>
              </template>
            </td>
          </tr>
        </tbody>
      </v-table>
    </TableScroll>

    <!-- A payment in another currency needs its USD amount typed in -->
    <v-dialog v-bind="dialogProps" v-model="convertOpen" max-width="480px">
      <v-card>
        <v-card-title class="dialog-title">Count {{ convertLabel }}</v-card-title>
        <v-card-text class="dialog-body">
          <p class="kofi-inbox__hint">
            This payment is not in USD. Enter its USD value manually.
          </p>
          <LabeledField label="Amount (USD)" required>
            <v-text-field
              v-model="convertAmount"
              type="number"
              min="0"
              step="0.01"
              prefix="$"
              density="comfortable"
              hide-details
            />
          </LabeledField>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <AppButton variant="ghost" @click="convertOpen = false">Cancel</AppButton>
          <AppButton variant="primary" icon="mdi-check" :busy="converting" @click="countConverted">
            Count
          </AppButton>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { format } from 'date-fns'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { useDialogProps } from '@/composables/useDialogProps'
import { KofiStatus, KOFI_STATUS_NAMES } from '@/globals'
import { formatUsd } from '@/services/funding'
import AppButton from '@/components/AppButton.vue'
import LabeledField from '@/components/LabeledField.vue'
import StatusTag from '@/components/StatusTag.vue'
import TableScroll from '@/components/TableScroll.vue'
import Skeleton from '@/components/Skeleton.vue'

const emit = defineEmits(['changed'])
const notify = useNotify()
const dialogProps = useDialogProps()

const payments = ref([])
const loading = ref(true)
const showHandled = ref(false)
const busyId = ref(null)

const shown = computed(() =>
  showHandled.value ? payments.value : payments.value.filter((p) => p.status === KofiStatus.Pending)
)

const isUsd = (payment) => (payment.currency ?? '').toUpperCase() === 'USD'
const formatDate = (timestamp) => format(new Date(timestamp), 'PP')
const amountText = (payment) =>
  isUsd(payment)
    ? formatUsd(payment.amount)
    : `${Number(payment.amount).toFixed(2)} ${payment.currency}`

const load = async () => {
  const res = await api.get('/kofi/admin/payments')
  payments.value = res.data
}

defineExpose({ reload: load })

const act = async (payment, action, body = {}) => {
  busyId.value = payment.kofiPaymentId
  try {
    await api.post(`/kofi/admin/payments/${payment.kofiPaymentId}/${action}`, body)
    await load()
    emit('changed')
    return true
  } catch (err) {
    notify.error('Could not update that payment.', err)
    return false
  } finally {
    busyId.value = null
  }
}

const convertOpen = ref(false)
const convertTarget = ref(null)
const convertAmount = ref('')
const converting = ref(false)
const convertLabel = computed(() => (convertTarget.value ? amountText(convertTarget.value) : ''))

const count = (payment) => {
  if (isUsd(payment)) return act(payment, 'count')
  convertTarget.value = payment
  convertAmount.value = ''
  convertOpen.value = true
}

const countConverted = async () => {
  const amountUsd = Number(convertAmount.value)
  if (!(amountUsd > 0)) {
    notify.error('Enter an amount above zero.')
    return
  }
  converting.value = true
  const done = await act(convertTarget.value, 'count', { amountUsd })
  converting.value = false
  if (done) convertOpen.value = false
}

onMounted(async () => {
  try {
    await load()
  } catch (err) {
    notify.error('Failed to load Ko-fi payments.', err)
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.kofi-inbox__bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 4px 20px;
  margin-bottom: 8px;
}

.kofi-inbox__hint {
  margin: 0;
  color: var(--tx-2);
  font-size: 13px;
}

.kofi-inbox__empty {
  margin: 0 0 12px;
  font-size: 14px;
}

.kofi-inbox__date,
.kofi-inbox__amount,
.kofi-inbox__actions {
  white-space: nowrap;
}

.kofi-inbox__message {
  max-width: 360px;
  overflow-wrap: anywhere;
}

.kofi-inbox__actions > * + * {
  margin-left: 6px;
}

.dialog-title {
  font-family: var(--font-condensed);
  font-weight: 700;
  text-transform: uppercase;
}

.dialog-body {
  display: flex;
  flex-direction: column;
  gap: 14px;
}
</style>
