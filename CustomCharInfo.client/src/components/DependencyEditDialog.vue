<template>
  <v-dialog v-bind="dialogProps" v-model="open" max-width="560px">
    <v-card>
      <v-card-title class="dialog-title">
        {{ dependency ? 'Edit dependency' : 'Add dependency' }}
      </v-card-title>
      <v-card-text class="dialog-body">
        <LabeledField label="Name" required hint="Up to 32 characters.">
          <v-text-field
            v-model="name"
            maxlength="32"
            density="comfortable"
            hide-details
            autofocus
          />
        </LabeledField>
        <LabeledField label="Download link" required>
          <v-text-field
            v-model="downloadLink"
            placeholder="https://"
            density="comfortable"
            hide-details
          />
        </LabeledField>
        <LabeledField
          label="Logo"
          hint="#F2F2F2 PNG, 128x128 preferred, up to 1 MB."
        >
          <ImageUploadField v-model="logo" :preview-max-height="96" />
        </LabeledField>
        <LabeledField
          label="Icon"
          hint="Used in place of a logo. Full MDI name (e.g. mdi-puzzle)."
        >
          <v-text-field
            v-model="icon"
            placeholder="mdi-"
            maxlength="64"
            density="comfortable"
            hide-details
            :prepend-inner-icon="iconPreview"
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
          :disabled="!canSave"
          @click="save"
        >
          Save
        </AppButton>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<script setup>
import { ref, computed, watch } from 'vue'
import api from '@/services/api'
import { useNotify } from '@/composables/useNotify'
import { useDialogProps } from '@/composables/useDialogProps'
import { useImageUpload } from '@/composables/useImageUpload'
import ImageUploadField from '@/components/ImageUploadField.vue'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'

const dialogProps = useDialogProps()
const open = defineModel({ type: Boolean, default: false })
const props = defineProps({
  dependency: { type: Object, default: null },
})
const emit = defineEmits(['saved'])

const notify = useNotify()
const { uploadIfNeeded } = useImageUpload()

const name = ref('')
const downloadLink = ref('')
const logo = ref('')
const icon = ref('')
const iconPreview = computed(() =>
  /^mdi-[a-z0-9-]+$/.test(icon.value.trim()) ? icon.value.trim() : undefined
)
const saving = ref(false)
const error = ref(null)

const canSave = computed(() => name.value.trim() && downloadLink.value.trim())

watch(open, (isOpen) => {
  if (!isOpen) return
  name.value = props.dependency?.name ?? ''
  downloadLink.value = props.dependency?.downloadLink ?? ''
  logo.value = props.dependency?.logoUrl ?? ''
  icon.value = props.dependency?.icon ?? ''
  error.value = null
})

function close() {
  open.value = false
}

async function save() {
  saving.value = true
  error.value = null
  try {
    const logoUrl = await uploadIfNeeded(logo.value, {
      type: 'dependency_logo',
      itemName: name.value.trim(),
    })
    const body = {
      name: name.value.trim(),
      downloadLink: downloadLink.value.trim(),
      logoUrl: logoUrl || null,
      icon: icon.value.trim() || null,
    }
    if (props.dependency) {
      await api.put(`/admin/dependencies/${props.dependency.dependencyId}`, body)
    } else {
      await api.post('/admin/dependencies', body)
    }
    notify.success('Dependency saved.')
    emit('saved')
    open.value = false
  } catch (err) {
    error.value = typeof err.response?.data === 'string' ? err.response.data : null
    notify.error('Could not save the dependency.', err)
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
