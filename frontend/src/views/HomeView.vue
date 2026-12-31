<script setup lang="ts">
import { useAppStore } from '../stores/app'
import MapComponent from '../components/MapComponent.vue'

const appStore = useAppStore()
</script>

<template>
  <div class="home-view">
    <MapComponent :season="appStore.currentSeason" />
  </div>
</template>

<style scoped>
.home-view {
  position: relative;
  width: 100%;
  height: calc(100vh - 56px - env(safe-area-inset-top));
  overflow: hidden;
  background: #0b0e13;
}

@media (max-width: 768px) {
  .home-view {
    height: calc(100vh - 52px - 66px - env(safe-area-inset-top) - env(safe-area-inset-bottom));
  }
}
</style>
