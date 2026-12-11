<template>
  <PageShell title="About global constants" tier="narrow">
    <div class="prose">
      <h2>What counts as a global constant?</h2>
      <p>
        A const should only be listed in a moveset's global consts if it pertains to a flag, int,
        float, or status that can be applied to ANY character.
      </p>
      <p>
        Constants that are only used by the moveset's fighter do not need to be listed. This is the
        case for most of a moveset's consts, and you shouldn't have to worry about global consts
        unless you run code on an opponent (usually via a global OPFF or hook).
      </p>

      <h2>What to enter</h2>
      <p>
        Enter the value as a hex and a short note on how the moveset uses it. The name it's given in
        code does not matter.
      </p>

      <h2>Picking a value</h2>
      <p>
        The main goal is for values to not be shared with any other mods or vanilla consts. To
        ensure a mod doesn't use the value you want, check the
        <router-link :to="{ name: 'Constants' }">constants list</router-link>. It shows every value
        a listed moveset already uses.
      </p>
      <p class="vanilla-ranges__lead">Vanilla values that are already in use:</p>
      <dl class="vanilla-ranges">
        <div class="vanilla-ranges__row">
          <dt>Flags</dt>
          <dd>0x20000000 - 0x20000115</dd>
        </div>
        <div class="vanilla-ranges__row">
          <dt>Ints</dt>
          <dd>0x10000000 - 0x10000109</dd>
        </div>
        <div class="vanilla-ranges__row">
          <dt>Floats</dt>
          <dd>0x0 - 0x6E</dd>
        </div>
        <div class="vanilla-ranges__row">
          <dt>Statuses</dt>
          <dd>0x0 - 0x37D</dd>
        </div>
      </dl>

      <h2>How it affects compatibility</h2>
      <p>
        If two movesets use the same value, both fighters in the same match may cause unintended
        side effects. It's impossible to tell what would happen, so listing what you use a value for
        can help maintain compatibility. The compatibility checker will only throw a warning, so it
        helps to report compatibility.
      </p>

      <p class="prose-closing">
        If you have any questions on how consts work, it's best to ask in a modding help server
        rather than assume.
      </p>
    </div>
  </PageShell>
</template>

<script setup>
import PageShell from '@/components/PageShell.vue'
</script>

<style scoped>
.vanilla-ranges__lead {
  margin-bottom: 8px;
}

.vanilla-ranges {
  margin: 0 0 16px;
  border: 1px solid var(--line);
  background: var(--panel-2);
}

.vanilla-ranges__row {
  display: grid;
  grid-template-columns: 96px 1fr;
  align-items: baseline;
  gap: 16px;
  padding: 8px 14px;
  border-bottom: 1px solid var(--line);
}

.vanilla-ranges__row:last-child {
  border-bottom: 0;
}

.vanilla-ranges dt {
  font-family: var(--font-condensed);
  font-weight: 700;
  text-transform: uppercase;
  color: var(--tx-2);
}

.vanilla-ranges dd {
  margin: 0;
  font-family: var(--font-mono);
  font-size: 14px;
}
</style>
