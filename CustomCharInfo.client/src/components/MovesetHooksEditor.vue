<template>
  <div class="list-editor">
    <div class="list-editor__head">
      <router-link to="/hooks/add" target="_blank" class="list-editor__hint">
        Don't see your hook? Submit it.
      </router-link>
      <AppButton
        variant="ghost"
        size="sm"
        :icon="showForm ? 'mdi-close' : 'mdi-plus'"
        @click="toggleForm"
      >
        {{ showForm ? 'Cancel' : 'Add a hook' }}
      </AppButton>
    </div>

    <!-- Add / edit -->
    <v-expand-transition>
      <div v-if="showForm" class="list-editor__form">
        <LabeledField label="Hook" required :error="draftError" class="list-editor__wide">
          <v-autocomplete
            v-model="draft.hookId"
            :items="hookOptions"
            :item-title="hookTitle"
            item-value="hookId"
            density="compact"
            hide-details
            @update:model-value="clearError"
          />
        </LabeledField>
        <LabeledField label="What it is used for" class="list-editor__wide">
          <v-text-field
            v-model="draft.description"
            :placeholder="`What does ${characterName || 'the character'} use this for?`"
            density="compact"
            hide-details
          />
        </LabeledField>
        <AppButton size="sm" icon="mdi-check" class="list-editor__commit" @click="commitDraft">
          {{ editingIndex !== null ? 'Update hook' : 'Add hook' }}
        </AppButton>
        <div v-if="showMethod || showEdition || showSlotHook" class="list-editor__edition">
          <LabeledField v-if="showMethod" label="Hooked through">
            <v-select
              v-model="draft.method"
              :items="methodOptions"
              density="compact"
              hide-details
            />
          </LabeledField>
          <LabeledField v-if="showEdition" label="Release">
            <v-select
              v-model="draft.edition"
              :items="editionOptions"
              density="compact"
              hide-details
            />
          </LabeledField>
          <v-checkbox
            v-if="showSlotHook"
            v-model="draft.slotHookUnderDionysus"
            label="Hooked per fighter under Dionysus"
            density="compact"
            hide-details
          />
        </div>
      </div>
    </v-expand-transition>

    <!-- List -->
    <ul v-if="hooks.length" class="list-editor__list">
      <li v-for="(entry, i) in hooks" :key="i" class="list-editor__row">
        <span class="list-editor__text">
          <strong class="mono">{{ hookName(entry, entry.method) }}</strong>
          <span class="muted">{{ entry.hookDescription }}</span>
          <span v-if="entry.description" class="faint">{{ entry.description }}</span>
          <StatusTag
            v-if="isBothMode && entry.edition"
            variant="neutral"
            :label="EDITION_NAMES[entry.edition]"
          />
          <StatusTag
            v-if="isSmashlineMethod(entry.method)"
            variant="neutral"
            :label="HOOK_METHOD_NAMES[entry.method]"
          />
          <StatusTag
            v-if="hasDionysus && entry.slotHookUnderDionysus"
            variant="neutral"
            label="Slot hook"
          />
        </span>
        <span class="list-editor__actions">
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === 0 }"
            aria-label="Move up"
            @click="moveItem(hooks, i, -1)"
          >
            <v-icon size="18">mdi-arrow-up</v-icon>
          </button>
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === hooks.length - 1 }"
            aria-label="Move down"
            @click="moveItem(hooks, i, 1)"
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
            @click="hooks.splice(i, 1)"
          >
            <v-icon size="18">mdi-delete</v-icon>
          </button>
        </span>
      </li>
    </ul>
    <p v-else class="list-editor__empty">No hooks yet.</p>
  </div>
</template>

<script setup>
import { ref, computed, watch } from 'vue'
import { DionysusMode, Edition, EDITION_NAMES, HookMethod, HOOK_METHOD_NAMES } from '@/globals'
import { editionOptions, hasDionysusRelease, appliesToDionysus } from '@/services/dionysus'
import { moveItem } from '@/services/listUtils'
import {
  hookName,
  hookTitle,
  hookMethods,
  hookMethodOptions,
  defaultHookMethod,
  isSmashlineMethod,
} from '@/services/hooks'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import StatusTag from '@/components/StatusTag.vue'

// Editable list of the hooks a moveset uses: { hookId, offset, vtable, hookDescription, description, edition, slotHookUnderDionysus, method }.
// offset, vtable, and hookDescription are copied from the chosen hook so the list can render without a lookup.
// The method choice shows only for a hook with a vtable slot, since any other hook can only be patched at its offset.
// The release choice shows only for a moveset with both releases, and the slot hook switch only for a row its Dionysus release uses.
const props = defineProps({
  hookOptions: { type: Array, default: () => [] },
  characterName: { type: String, default: '' },
  dionysusMode: { type: Number, default: DionysusMode.NonDionysusOnly },
})
const hooks = defineModel({ type: Array, default: () => [] })

const emptyDraft = () => ({
  hookId: null,
  description: '',
  edition: Edition.Both,
  slotHookUnderDionysus: false,
  method: HookMethod.OffsetPatch,
})
const draft = ref(emptyDraft())
const draftError = ref('')
const showForm = ref(false)
const editingIndex = ref(null)

const clearError = () => {
  draftError.value = ''
}

const isBothMode = computed(() => props.dionysusMode === DionysusMode.Both)
const hasDionysus = computed(() => hasDionysusRelease(props.dionysusMode))
const showEdition = isBothMode
const draftEdition = computed(() => (isBothMode.value ? draft.value.edition : Edition.Both))
const showSlotHook = computed(() => hasDionysus.value && appliesToDionysus(draftEdition.value))

const draftHook = computed(() => props.hookOptions.find((h) => h.hookId === draft.value.hookId))
const methodOptions = computed(() => hookMethodOptions(draftHook.value))
const showMethod = computed(() => !!draftHook.value?.vtable)

watch(draftHook, (hook) => {
  if (hook && !hookMethods(hook).includes(draft.value.method))
    draft.value.method = defaultHookMethod(hook)
})

// Closing the form also discards any in-progress edit.
const toggleForm = () => {
  showForm.value = !showForm.value
  if (!showForm.value) {
    editingIndex.value = null
    draft.value = emptyDraft()
    draftError.value = ''
  }
}

const commitDraft = () => {
  if (!draft.value.hookId) return
  const hook = props.hookOptions.find((h) => h.hookId === draft.value.hookId)
  if (!hook) return

  const duplicate = hooks.value.findIndex((h) => h.hookId === hook.hookId)
  if (duplicate !== -1 && duplicate !== editingIndex.value) {
    draftError.value = 'Hook is already added!'
    return
  }

  const entry = {
    hookId: hook.hookId,
    offset: hook.offset,
    vtable: hook.vtable ?? null,
    hookDescription: hook.description,
    description: draft.value.description,
    edition: draftEdition.value,
    slotHookUnderDionysus: showSlotHook.value && !!draft.value.slotHookUnderDionysus,
    method: hookMethods(hook).includes(draft.value.method)
      ? draft.value.method
      : defaultHookMethod(hook),
  }

  if (editingIndex.value !== null) {
    hooks.value[editingIndex.value] = entry
    editingIndex.value = null
  } else {
    hooks.value.push(entry)
  }

  draft.value = emptyDraft()
  showForm.value = false
}

const editEntry = (i) => {
  editingIndex.value = i
  const entry = hooks.value[i]
  draft.value = {
    hookId: entry.hookId,
    description: entry.description,
    edition: entry.edition ?? Edition.Both,
    slotHookUnderDionysus: !!entry.slotHookUnderDionysus,
    method: entry.method ?? HookMethod.OffsetPatch,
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
  grid-template-columns: 1fr 1fr auto;
  gap: 12px;
  align-items: end;
  padding: 14px;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.list-editor__commit {
  margin-bottom: 5px;
}

.list-editor__edition {
  display: flex;
  flex-wrap: wrap;
  align-items: end;
  gap: 4px 20px;
  grid-column: 1 / -1;
}

.list-editor__edition > :first-child {
  min-width: 220px;
}

.list-editor__note {
  grid-column: 1 / -1;
  margin: 0;
  color: var(--tx-3);
  font-size: 12px;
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
