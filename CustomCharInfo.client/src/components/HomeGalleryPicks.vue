<template>
  <template v-if="loading || shown.length">
    <SectionHeading title="From the gallery" />
    <div v-if="loading" class="picks">
      <div v-for="n in SHOWN_COUNT" :key="n" class="pick">
        <Skeleton variant="card" width="100%" class="pick__skeleton" />
        <Skeleton variant="title" width="40%" />
        <Skeleton variant="text" width="70%" />
      </div>
    </div>
    <div v-else class="picks reveal">
      <router-link
        v-for="item in shown"
        :key="item.movesetMediaId"
        :to="{ name: 'MovesetDetail', params: { movesetId: item.movesetId } }"
        class="pick"
      >
        <span class="pick__frame">
          <img :src="mediaThumbUrl(item)" alt="" loading="lazy" />
          <span v-if="item.kind === MediaKind.Video" class="pick__tag">
            <v-icon size="12">mdi-play</v-icon>
            VIDEO
          </span>
        </span>
        <span class="pick__name">{{ item.moddedCharName }}</span>
        <span v-if="item.description" class="pick__description">{{ item.description }}</span>
      </router-link>
    </div>
  </template>
</template>

<script setup>
import { ref, onMounted } from 'vue'
import api from '@/services/api'
import { MediaKind } from '@/globals'
import { mediaThumbUrl, pickRandomSpread } from '@/services/media'
import SectionHeading from '@/components/SectionHeading.vue'
import Skeleton from '@/components/Skeleton.vue'

const SHOWN_COUNT = 3

const loading = ref(true)
const shown = ref([])

onMounted(async () => {
  try {
    const res = await api.get('/media/picks')
    if (res.data.length >= SHOWN_COUNT)
      shown.value = pickRandomSpread(res.data, SHOWN_COUNT, (item) => item.movesetId)
  } catch {
    shown.value = []
  } finally {
    loading.value = false
  }
})
</script>

<style scoped>
.picks {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 16px;
}

.pick {
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-width: 0;
  color: var(--tx);
  text-decoration: none;
}

.pick__frame {
  position: relative;
  display: block;
  aspect-ratio: 16 / 9;
  border: 1px solid var(--line);
  background: var(--panel-2);
  transition: border-color var(--dur-fast) var(--ease);
}

.pick:hover .pick__frame,
.pick:focus-visible .pick__frame {
  border-color: var(--white);
}

.pick__frame img {
  display: block;
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.picks .pick__skeleton {
  height: auto;
  aspect-ratio: 16 / 9;
}

.pick__tag {
  position: absolute;
  left: 8px;
  bottom: 8px;
  display: inline-flex;
  align-items: center;
  gap: 3px;
  padding: 2px 6px;
  background: var(--bg);
  color: var(--white);
  font-family: var(--font-condensed);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.06em;
}

.pick__name {
  font-family: var(--font-condensed);
  font-size: 16px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.04em;
}

.pick__description {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  line-clamp: 2;
  overflow: hidden;
  font-size: 13px;
  line-height: 1.4;
  color: var(--tx-2);
}

@media (max-width: 959px) {
  .picks {
    grid-template-columns: 1fr;
  }
}
</style>
