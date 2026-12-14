<template>
  <ScrollingHero />

  <!-- Disabled message -->
  <div v-if="siteDisabled" class="tier tier-standard text-center mb-5">
    <blockquote class="twitter-tweet" data-theme="dark" data-dnt="true" align="center">
      <p lang="en" dir="ltr">
        UMC is currently down due to high site traffic. Please be patient as I come up with a
        solution.<br /><br />This will most likely involve upgrading the service plan UMC is being
        hosted with.<br /><br />Any donation to my Ko-Fi would be appreciated to help cover server
        costs &lt;3
      </p>
      &mdash; Lily Lambda (@LilyLambda)
      <a href="https://twitter.com/LilyLambda/status/2033029378116841947?ref_src=twsrc%5Etfw"
        >March 15, 2026</a
      >
    </blockquote>
  </div>

  <!-- Main site -->
  <PageShell v-else title="Custom Movesets" tier="grid" size="lg" over-hero :head="false">
    <SectionHeading title="Recent releases" :to="{ name: 'Movesets' }" link-label="All movesets" />
    <div ref="recentEl">
      <SkeletonList v-if="loading" :count="RELEASE_LIMIT" :max-rows="RELEASE_ROWS" />
      <MovesetList v-else class="reveal" :movesets="recentReleases" :max-rows="RELEASE_ROWS" />
    </div>

    <!-- Funding 2nd if current month is covered, 4th if not. Trades with Gallery -->
    <HomeGalleryPicks v-if="monthCovered" />
    <FundingBand v-else />

    <SectionHeading title="Upcoming movesets" />
    <SkeletonList v-if="loading" :count="RELEASE_LIMIT" :max-rows="RELEASE_ROWS" />
    <MovesetList v-else class="reveal" :movesets="upcomingReleases" :max-rows="RELEASE_ROWS" />

    <FundingBand v-if="monthCovered" />
    <HomeGalleryPicks v-else />

    <template v-if="showRecentlyUpdated">
      <SectionHeading title="Recently updated" />
      <MovesetList
        class="reveal"
        :movesets="updatedMovesets.slice(0, RELEASE_LIMIT)"
        :max-rows="RELEASE_ROWS"
      />
    </template>

    <template v-if="latestBlogPost">
      <SectionHeading title="Latest from the blog" :to="{ name: 'Blog' }" link-label="View blog" />
      <BlogPost :post="latestBlogPost" />
    </template>

    <template v-if="showBetaSection">
      <SectionHeading title="Currently in beta" />
      <MovesetList :movesets="betaMovesets" />
    </template>

    <SectionHeading title="Featured" :to="{ name: 'Movesets' }" link-label="All movesets" />
    <SkeletonList v-if="loading" />
    <MovesetList v-else class="reveal" :movesets="adminPicks" />
  </PageShell>
</template>

<script setup>
import { ref, onMounted, onBeforeUnmount, computed, nextTick } from 'vue'
import { useHead } from '@unhead/vue'
import api from '@/services/api'
import { ReleaseState } from '@/globals'
import { localDateToDateOnlyString, compareDateOnlyStrings } from '@/services/dateOnly'
import { upcomingCandidates, orderUpcoming } from '@/services/upcoming'
import { recentlyUpdated, RECENTLY_UPDATED_MINIMUM } from '@/services/recentUpdates'
import { useFunding } from '@/composables/useFunding'

import ScrollingHero from '@/components/ScrollingHero.vue'
import PageShell from '@/components/PageShell.vue'
import SectionHeading from '@/components/SectionHeading.vue'
import SkeletonList from '@/components/SkeletonList.vue'
import MovesetList from '@/components/MovesetList.vue'
import BlogPost from '@/components/BlogPost.vue'
import HomeGalleryPicks from '@/components/HomeGalleryPicks.vue'
import FundingBand from '@/components/FundingBand.vue'

useHead({
  title: 'Ultimate Moveset Compatibility',
  meta: [
    {
      name: 'description',
      content: 'View information on Super Smash Bros. Ultimate custom movesets.',
    },
    { property: 'og:title', content: 'Ultimate Moveset Compatibility' },
    {
      property: 'og:description',
      content: 'View information on Super Smash Bros. Ultimate custom movesets.',
    },
    { name: 'twitter:title', content: 'Ultimate Moveset Compatibility' },
    {
      name: 'twitter:description',
      content: 'View information on Super Smash Bros. Ultimate custom movesets.',
    },
  ],
})

// Every home section but Recently updated is drawn from the admin picks.
const adminPicks = ref([])

const updateCandidates = ref([])

// Recent and Upcoming show this many rows; the widest grid tier fits five cards per row, so ten is enough.
const RELEASE_ROWS = 2
const RELEASE_LIMIT = 10
const latestBlogPost = ref(null)
const siteDisabled = ref(false)
const loading = ref(true)

const recentReleases = computed(() => {
  const todayStr = localDateToDateOnlyString(new Date())

  return adminPicks.value
    .filter((m) => m.releaseDate && compareDateOnlyStrings(m.releaseDate, todayStr) <= 0)
    .sort((a, b) => compareDateOnlyStrings(b.releaseDate, a.releaseDate))
    .slice(0, RELEASE_LIMIT)
})

// Admin-placed movesets first, then the rest by date
const upcomingReleases = computed(() => {
  const todayStr = localDateToDateOnlyString(new Date())
  return orderUpcoming(upcomingCandidates(adminPicks.value, todayStr)).slice(0, RELEASE_LIMIT)
})

const { funding } = useFunding()
const monthCovered = computed(() => Boolean(funding.value?.fundedThrough))

const recentEl = ref(null)
const recentColumns = ref(RELEASE_LIMIT / RELEASE_ROWS)
let recentObserver = null

const measureRecentColumns = () => {
  const grid = recentEl.value?.querySelector('.moveset-grid')
  if (!grid) return
  const columns = getComputedStyle(grid).gridTemplateColumns.split(' ').filter(Boolean).length
  if (columns > 0) recentColumns.value = columns
}

const updatedMovesets = computed(() => {
  const shown = recentReleases.value.slice(0, recentColumns.value * RELEASE_ROWS)
  return recentlyUpdated(updateCandidates.value, new Set(shown.map((m) => m.movesetId)))
})

const showRecentlyUpdated = computed(
  () => !loading.value && updatedMovesets.value.length >= RECENTLY_UPDATED_MINIMUM
)

const betaMovesets = computed(() =>
  adminPicks.value.filter((m) => m.releaseStateId === ReleaseState.OpenBeta)
)

const showBetaSection = computed(() => betaMovesets.value.length >= 3)

const fetchUpdateCandidates = async () => {
  try {
    const res = await api.get('/movesets', { params: { updatedOnly: true } })
    updateCandidates.value = res.data
  } catch {
    updateCandidates.value = []
  }
}

const fetchLatestBlogPost = async () => {
  try {
    const res = await api.get('/blog')
    latestBlogPost.value = res.data
      .filter((p) => p.postedDate)
      .sort((a, b) => Date.parse(b.postedDate) - Date.parse(a.postedDate))[0]
  } catch {
    latestBlogPost.value = null
  }
}

function loadTwitterScript() {
  if (!document.getElementById('twitter-wjs')) {
    const script = document.createElement('script')
    script.id = 'twitter-wjs'
    script.src = 'https://platform.twitter.com/widgets.js'
    script.async = true
    document.body.appendChild(script)
  } else if (window.twttr) {
    window.twttr.widgets.load()
  }
}

onMounted(() => {
  if (!recentEl.value || typeof ResizeObserver === 'undefined') return
  recentObserver = new ResizeObserver(measureRecentColumns)
  recentObserver.observe(recentEl.value)
})

onBeforeUnmount(() => recentObserver?.disconnect())

onMounted(async () => {
  try {
    const res = await api.get('/movesets', { params: { adminPickOnly: true } })
    adminPicks.value = res.data
    loading.value = false
    nextTick(measureRecentColumns)
    await Promise.all([fetchUpdateCandidates(), fetchLatestBlogPost()])
  } catch {
    siteDisabled.value = true
    await nextTick()
    loadTwitterScript()
  }
})
</script>
