<template>
  <div class="list-editor">
    <div class="list-editor__head">
      <router-link :to="{ name: 'ConstantsGuide' }" target="_blank" class="list-editor__hint">
        Learn more about global constants
      </router-link>
      <AppButton
        variant="ghost"
        size="sm"
        :icon="showForm ? 'mdi-close' : 'mdi-plus'"
        @click="toggleForm"
      >
        {{ showForm ? 'Cancel' : 'Add a constant' }}
      </AppButton>
    </div>

    <!-- Add / edit -->
    <v-expand-transition>
      <div v-if="showForm" class="list-editor__form">
        <LabeledField label="Value" required :error="draftError">
          <v-text-field
            v-model="draft.value"
            placeholder="0x1F"
            class="mono-input"
            density="compact"
            hide-details
            @update:model-value="clearError"
          />
        </LabeledField>
        <LabeledField label="Kind" required>
          <v-select
            v-model="draft.kind"
            :items="kindOptions"
            item-title="title"
            item-value="value"
            density="compact"
            hide-details
            @update:model-value="clearError"
          />
        </LabeledField>
        <LabeledField label="What it is used for" class="list-editor__wide">
          <v-text-field
            v-model="draft.description"
            maxlength="255"
            :placeholder="`What does ${characterName || 'the character'} use this for?`"
            density="compact"
            hide-details
          />
        </LabeledField>
        <AppButton size="sm" icon="mdi-check" class="list-editor__commit" @click="commitDraft">
          {{ editingIndex !== null ? 'Update constant' : 'Add constant' }}
        </AppButton>
        <p v-if="takenBy.length" class="list-editor__taken">
          <v-icon size="16">mdi-alert</v-icon>
          {{ formatOffset(normalizedDraft) }} is already used as a
          {{ CONSTANT_KIND_NAMES[draft.kind].toLowerCase() }} by {{ takenBy.join(', ') }}. Movesets
          that share a constant are only compatible with caveats.
        </p>
      </div>
    </v-expand-transition>

    <!-- List -->
    <ul v-if="constants.length" class="list-editor__list">
      <li v-for="(entry, i) in constants" :key="i" class="list-editor__row">
        <span class="list-editor__text">
          <strong class="mono">{{ formatOffset(entry.value) }}</strong>
          <span class="muted">{{ CONSTANT_KIND_NAMES[entry.kind] }}</span>
          <span v-if="entry.description" class="faint">{{ entry.description }}</span>
        </span>
        <span class="list-editor__actions">
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === 0 }"
            aria-label="Move up"
            @click="moveItem(constants, i, -1)"
          >
            <v-icon size="18">mdi-arrow-up</v-icon>
          </button>
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === constants.length - 1 }"
            aria-label="Move down"
            @click="moveItem(constants, i, 1)"
          >
            <v-icon size="18">mdi-arrow-down</v-icon>
          </button>
          <button type="button" class="icon-btn" aria-label="Edit" @click="editEntry(i)">
            <v-icon size="18">mdi-pencil</v-icon>
          </button>
          <button
            type="button"
            class="icon-btn icon-btn--danger"
            aria-label="Remove"
            @click="constants.splice(i, 1)"
          >
            <v-icon size="18">mdi-delete</v-icon>
          </button>
        </span>
      </li>
    </ul>
    <p v-else class="list-editor__empty">No global constants yet.</p>
  </div>
</template>

<script setup>
import { ref, computed } from 'vue'
import { moveItem } from '@/services/listUtils'
import { formatOffset, normalizeOffset } from '@/services/offsets'
import { ConstantKind, CONSTANT_KIND_NAMES } from '@/globals'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'

// List of global consts
const props = defineProps({
  usedConstants: { type: Array, default: () => [] },
  movesetId: { type: [Number, String], default: null },
  characterName: { type: String, default: '' },
})
const constants = defineModel({ type: Array, default: () => [] })

const kindOptions = Object.values(ConstantKind).map((value) => ({
  value,
  title: CONSTANT_KIND_NAMES[value],
}))

const emptyDraft = () => ({ value: '', kind: ConstantKind.Flag, description: '' })
const draft = ref(emptyDraft())
const draftError = ref('')
const showForm = ref(false)
const editingIndex = ref(null)

const normalizedDraft = computed(() => normalizeOffset(draft.value.value))

// Other movesets that use the same value & kind
const takenBy = computed(() => {
  if (!normalizedDraft.value) return []
  const names = props.usedConstants
    .filter(
      (c) =>
        c.value === normalizedDraft.value &&
        c.kind === draft.value.kind &&
        c.movesetId !== Number(props.movesetId)
    )
    .map((c) => c.moddedCharName)
  return [...new Set(names)]
})

const clearError = () => {
  draftError.value = ''
}

// Closing the form discards in-progress edits
const toggleForm = () => {
  showForm.value = !showForm.value
  if (!showForm.value) {
    editingIndex.value = null
    draft.value = emptyDraft()
    draftError.value = ''
  }
}

const commitDraft = () => {
  const value = normalizedDraft.value
  if (!value) {
    draftError.value = 'Enter a hex value of up to 8 digits.'
    return
  }
  const duplicate = constants.value.findIndex(
    (c) => c.value === value && c.kind === draft.value.kind
  )
  if (duplicate !== -1 && duplicate !== editingIndex.value) {
    draftError.value = 'This moveset already lists that value.'
    return
  }

  const entry = {
    value,
    kind: draft.value.kind,
    description: draft.value.description?.trim() ?? '',
  }

  if (editingIndex.value !== null) {
    constants.value[editingIndex.value] = entry
    editingIndex.value = null
  } else {
    constants.value.push(entry)
  }

  draft.value = emptyDraft()
  showForm.value = false
}

const editEntry = (i) => {
  editingIndex.value = i
  const entry = constants.value[i]
  draft.value = {
    value: formatOffset(entry.value),
    kind: entry.kind,
    description: entry.description ?? '',
  }
  draftError.value = ''
  showForm.value = true
}
</script>

<style scoped>
.list-editor {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.list-editor__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.list-editor__hint {
  font-size: 12px;
  color: var(--tx-2);
}

.list-editor__form {
  display: grid;
  grid-template-columns: 1fr 1fr 2fr auto;
  gap: 12px;
  align-items: end;
  padding: 14px;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.list-editor__commit {
  margin-bottom: 5px;
}

.list-editor__taken {
  grid-column: 1 / -1;
  display: flex;
  align-items: center;
  gap: 6px;
  margin: 0;
  color: var(--warn);
  font-size: 13px;
}

.mono-input :deep(input) {
  font-family: var(--font-mono);
}

.list-editor__list {
  margin: 0;
  padding: 0;
  list-style: none;
}

.list-editor__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 8px 0;
  border-bottom: 1px solid var(--line);
  font-size: 14px;
}

.list-editor__row:last-child {
  border-bottom: 0;
}

.list-editor__text {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 8px;
  min-width: 0;
}

.list-editor__actions {
  display: flex;
  gap: 2px;
  flex: none;
}

.list-editor__empty {
  margin: 0;
  color: var(--tx-3);
  font-size: 13px;
}

.icon-btn {
  display: flex;
  padding: 4px;
  border: 0;
  background: none;
  color: var(--tx-2);
  cursor: pointer;
  transition: color var(--dur-fast) var(--ease);
}

.icon-btn:hover {
  color: var(--white);
}

.icon-btn--danger:hover {
  color: var(--err);
}

.icon-btn--hidden {
  visibility: hidden;
  pointer-events: none;
}

@media (max-width: 959px) {
  .list-editor__form {
    grid-template-columns: 1fr;
  }

  .list-editor__commit {
    margin-bottom: 0;
  }
}
</style>
