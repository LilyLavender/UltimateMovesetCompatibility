<template>
  <v-dialog v-bind="dialogProps" v-model="open" max-width="560px">
    <v-card>
      <v-card-title class="dialog-title">Edit plugin</v-card-title>
      <v-card-text class="dialog-body">
        <LabeledField label="Name" required hint="Up to 64 characters.">
          <v-text-field
            v-model="name"
            maxlength="64"
            density="comfortable"
            hide-details
            autofocus
          />
        </LabeledField>
        <LabeledField label="Default link">
          <v-text-field
            v-model="defaultLink"
            maxlength="255"
            placeholder="https://"
            density="comfortable"
            hide-details
          />
        </LabeledField>
        <p v-if="error" class="error-text">{{ error }}</p>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <AppButton variant="ghost" @click="close">Cancel</AppButton>
        <AppButton
          variant="primary"
          icon="mdi-check"
          :busy="saving"
          :disabled="!name.trim()"
          @click="save"
        >
          Save
        </AppButton>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup>
import { ref, watch } from 'vue'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { useDialogProps } from '@/composables/useDialogProps'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'

const dialogProps = useDialogProps()
const open = defineModel({ type: Boolean, default: false })
const props = defineProps({
  plugin: { type: Object, default: null },
})
const emit = defineEmits(['saved'])

const notify = useNotify()

const name = ref('')
const defaultLink = ref('')
const saving = ref(false)
const error = ref(null)

watch(open, (isOpen) => {
  if (!isOpen || !props.plugin) return
  name.value = props.plugin.pluginName ?? ''
  defaultLink.value = props.plugin.defaultLearnMoreUrl ?? ''
  error.value = null
})

function close() {
  open.value = false
}

async function save() {
  if (!props.plugin) return
  saving.value = true
  error.value = null
  try {
    await api.put(`/plugins/${props.plugin.pluginId}`, {
      name: name.value.trim(),
      defaultLearnMoreUrl: defaultLink.value.trim(),
    })
    notify.success('Plugin saved.')
    emit('saved')
    open.value = false
  } catch (err) {
    error.value = typeof err.response?.data === 'string' ? err.response.data : null
    notify.error('Could not save the plugin.', err)
  } finally {
    saving.value = false
  }
}
</script>

<style scoped>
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

.error-text {
  margin: 0;
  color: var(--err);
  font-size: 13px;
}
</style>
