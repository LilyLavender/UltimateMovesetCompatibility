<template>
  <div class="list-editor">
    <div class="list-editor__head">
      <a
        href="https://docs.google.com/spreadsheets/d/16SEU3MibrzTJHTjxJb7c5e7JzGgrfWY_c_hqNJtGvNY/"
        target="_blank"
        rel="noopener"
        class="list-editor__hint offsite"
      >
        Learn more about articles
      </a>
      <AppButton
        variant="ghost"
        size="sm"
        :icon="showForm ? 'mdi-close' : 'mdi-plus'"
        @click="toggleForm"
      >
        {{ showForm ? 'Cancel' : 'Add an article' }}
      </AppButton>
    </div>

    <!-- Add / edit -->
    <v-expand-transition>
      <div v-if="showForm" class="list-editor__form">
        <LabeledField label="Article" required class="list-editor__wide">
          <v-autocomplete
            v-model="draft.articleId"
            :items="pickerOptions"
            :item-title="(item) => `${item.vanillaCharInternalName}_${item.articleName}`"
            item-value="articleId"
            density="compact"
            hide-details
          />
        </LabeledField>
        <LabeledField label="Modded internal name">
          <v-text-field
            v-model="draft.moddedName"
            placeholder="e.g. shortaxe"
            density="compact"
            hide-details
          />
        </LabeledField>
        <LabeledField label="Display name">
          <v-text-field
            v-model="draft.description"
            placeholder="e.g. Short Axe"
            density="compact"
            hide-details
          />
        </LabeledField>
        <AppButton size="sm" icon="mdi-check" class="list-editor__commit" @click="commitDraft">
          {{ editingIndex !== null ? 'Update article' : 'Add article' }}
        </AppButton>
        <div v-if="isBothMode" class="list-editor__edition">
          <LabeledField label="Release" :hint="draftIsOwnArticle ? OWN_ARTICLE_HINT : ''">
            <v-select
              :model-value="draftEdition"
              :items="editionOptions"
              :disabled="draftIsOwnArticle"
              density="compact"
              hide-details
              @update:model-value="draft.edition = $event"
            />
          </LabeledField>
        </div>
      </div>
    </v-expand-transition>

    <!-- List -->
    <ul v-if="articles.length" class="list-editor__list">
      <li v-for="(entry, i) in articles" :key="i" class="list-editor__row">
        <span class="list-editor__text">
          <strong>{{ entry.description }}</strong>
          <span class="mono muted">{{ articleName(entry.articleId) }}</span>
          <span class="faint">({{ entry.moddedName }})</span>
          <StatusTag
            v-if="isBothMode && entry.edition"
            variant="neutral"
            :label="EDITION_NAMES[entry.edition]"
          />
          <StatusTag
            v-if="entryIssue(entry)"
            variant="err"
            :label="OWN_ARTICLE_ISSUE_LABELS[entryIssue(entry)]"
          />
        </span>
        <span class="list-editor__actions">
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === 0 }"
            aria-label="Move up"
            @click="moveItem(articles, i, -1)"
          >
            <v-icon size="18">mdi-arrow-up</v-icon>
          </button>
          <button
            type="button"
            class="icon-btn"
            :class="{ 'icon-btn--hidden': i === articles.length - 1 }"
            aria-label="Move down"
            @click="moveItem(articles, i, 1)"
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
            @click="articles.splice(i, 1)"
          >
            <v-icon size="18">mdi-delete</v-icon>
          </button>
        </span>
      </li>
    </ul>
    <p v-else class="list-editor__empty">No cloned articles yet.</p>
  </div>
</template>

<script setup>
import { computed, ref } from 'vue'
import { moveItem } from '@/services/listUtils'
import { DionysusMode, Edition, EDITION_NAMES } from '@/globals'
import {
  editionOptions,
  hasDionysusRelease,
  ownArticleIssue,
  OwnArticleIssue,
} from '@/services/dionysus'
import LabeledField from '@/components/LabeledField.vue'
import AppButton from '@/components/AppButton.vue'
import StatusTag from '@/components/StatusTag.vue'

// Editable list of a moveset's cloned articles: { articleId, moddedName, description, edition }.
// The release choice shows only for a moveset with both releases.
// The list is edited in place through v-model; the parent submits it as-is.
// Articles of the moveset's own character can be picked only when it has a Dionysus release.
// With both releases such a row is locked to Dionysus only; rows that break either rule are flagged.
const props = defineProps({
  articleOptions: { type: Array, default: () => [] },
  vanillaCharInternalName: { type: String, default: '' },
  dionysusMode: { type: Number, default: DionysusMode.NonDionysusOnly },
})
const articles = defineModel({ type: Array, default: () => [] })

const emptyDraft = () => ({
  articleId: null,
  moddedName: '',
  description: '',
  edition: Edition.Both,
})
const draft = ref(emptyDraft())
const showForm = ref(false)
const editingIndex = ref(null)

const isBothMode = computed(() => props.dionysusMode === DionysusMode.Both)

const isSameCharacter = (id) =>
  !!props.vanillaCharInternalName &&
  props.articleOptions.find((a) => a.articleId === id)?.vanillaCharInternalName ===
    props.vanillaCharInternalName

const OWN_ARTICLE_HINT = "Only Dionysus can clone a fighter's own articles."
const OWN_ARTICLE_ISSUE_LABELS = {
  [OwnArticleIssue.NotAllowed]: 'Same character as this moveset',
  [OwnArticleIssue.NeedsDionysusOnly]: 'Own article, must be Dionysus only',
}

const entryIssue = (entry) =>
  isSameCharacter(entry.articleId) ? ownArticleIssue(props.dionysusMode, entry.edition) : null

const pickerOptions = computed(() =>
  hasDionysusRelease(props.dionysusMode)
    ? props.articleOptions
    : props.articleOptions.filter(
        (a) => a.vanillaCharInternalName !== props.vanillaCharInternalName
      )
)

const draftIsOwnArticle = computed(() => isSameCharacter(draft.value.articleId))
const draftEdition = computed(() => {
  if (!isBothMode.value) return Edition.Both
  return draftIsOwnArticle.value ? Edition.DionysusOnly : draft.value.edition
})

const articleName = (id) => {
  const article = props.articleOptions.find((a) => a.articleId === id)
  return article ? `${article.vanillaCharInternalName}_${article.articleName}` : 'Unknown'
}

// Closing the form also discards any in-progress edit.
const toggleForm = () => {
  showForm.value = !showForm.value
  if (!showForm.value) {
    editingIndex.value = null
    draft.value = emptyDraft()
  }
}

const commitDraft = () => {
  if (!draft.value.articleId) return
  const entry = { ...draft.value, edition: draftEdition.value }
  if (editingIndex.value !== null) {
    articles.value[editingIndex.value] = entry
    editingIndex.value = null
  } else {
    articles.value.push(entry)
  }
  draft.value = emptyDraft()
  showForm.value = false
}

// An entry whose article is not allowed opens with it cleared so a valid one is picked in its place.
const editEntry = (i) => {
  editingIndex.value = i
  const entry = articles.value[i]
  draft.value = {
    ...entry,
    edition: entry.edition ?? Edition.Both,
    articleId: entryIssue(entry) === OwnArticleIssue.NotAllowed ? null : entry.articleId,
  }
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
  grid-template-columns: 2fr 1fr 1fr auto;
  gap: 12px;
  align-items: end;
  padding: 14px;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.list-editor__commit {
  margin-bottom: 5px;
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

.list-editor__edition {
  grid-column: 1 / -1;
  max-width: 260px;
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
