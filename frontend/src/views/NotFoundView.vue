<script setup lang="ts">
import { Compass, Map as MapIcon, Newspaper } from 'lucide-vue-next'
</script>

<template>
  <div class="not-found-page">
    <div class="not-found-card glass-panel">
      <div class="not-found-icon"><Compass :size="46" :stroke-width="1.6" /></div>
      <h1>Страница не найдена</h1>
      <p>Возможно, ссылка устарела или в адресе опечатка. Вернитесь на карту — там можно найти компанию на покатушку.</p>
      <div class="not-found-actions">
        <router-link to="/" class="btn-home">
          <MapIcon :size="16" :stroke-width="1.85" /> Открыть карту
        </router-link>
        <router-link to="/feed" class="btn-feed">
          <Newspaper :size="16" :stroke-width="1.85" /> Перейти в ленту
        </router-link>
      </div>
    </div>
  </div>
</template>

<style scoped>
.not-found-page {
  min-height: 70vh;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 24px 12px;
  color: #fff;
}
.not-found-card {
  max-width: 520px;
  width: 100%;
  text-align: center;
  padding: 36px 24px;
  border-radius: 16px;
  background: rgba(26, 26, 36, 0.85);
  border: 1px solid rgba(255, 255, 255, 0.08);
}
.not-found-icon {
  display: flex;
  justify-content: center;
  color: var(--text-muted);
  margin-bottom: 12px;
}
.not-found-card h1 { margin: 0 0 10px; font-size: 1.5rem; }
.not-found-card p { margin: 0 0 20px; color: var(--text-muted, #98a2b3); line-height: 1.5; }
.not-found-actions { display: flex; gap: 10px; justify-content: center; flex-wrap: wrap; }
.btn-home, .btn-feed {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 44px;
  padding: 10px 18px;
  border-radius: 10px;
  font-weight: 700;
  text-decoration: none;
}
.btn-home { background: var(--accent-primary, #ff5a1f); color: #0b0e13; }
.btn-feed { background: #1c222e; color: #fff; border: 1px solid rgba(255, 255, 255, 0.14); }
</style>
