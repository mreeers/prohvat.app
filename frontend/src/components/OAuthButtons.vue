<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import api from '../services/api'
import { getApiBaseUrl } from '../config/env'

const providerFlags = ref<Record<string, boolean>>({})

const oauthButtons = computed(() => {
  const catalog = [
    { id: 'vk', label: 'VK ID', className: 'oauth-vk' },
    { id: 'yandex', label: 'Яндекс ID', className: 'oauth-yandex' },
    { id: 'sber', label: 'Сбер ID', className: 'oauth-sber' },
    { id: 'max', label: 'MAX', className: 'oauth-max' },
  ]
  return catalog.filter((item) => providerFlags.value?.[item.id] === true)
})

const startUrl = (providerId: string) => {
  return `${getApiBaseUrl()}/auth/oauth/${providerId}/start`
}

onMounted(async () => {
  try {
    const res = await api.get('/auth/providers')
    providerFlags.value = res.data || {}
  } catch {
    providerFlags.value = {}
  }
})
</script>

<template>
  <div v-if="oauthButtons.length > 0" class="oauth-block">
    <div class="oauth-divider">
      <span>или через</span>
    </div>
    <div class="oauth-buttons">
      <a
        v-for="item in oauthButtons"
        :key="item.id"
        :href="startUrl(item.id)"
        class="oauth-btn"
        :class="item.className"
        :data-provider="item.id"
      >
        {{ item.label }}
      </a>
    </div>
  </div>
</template>

<style scoped>
.oauth-block {
  margin-top: 16px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.oauth-divider {
  width: 100%;
  display: flex;
  align-items: center;
  gap: 10px;
  color: var(--text-muted);
  font-size: 0.78rem;
}

.oauth-divider::before,
.oauth-divider::after {
  content: '';
  flex: 1;
  height: 1px;
  background: rgba(255, 255, 255, 0.1);
}

.oauth-buttons {
  display: flex;
  flex-direction: column;
  gap: 8px;
  width: 100%;
}

.oauth-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  box-sizing: border-box;
  min-height: 42px;
  padding: 10px 14px;
  border-radius: 10px;
  color: #fff;
  font-weight: 700;
  font-size: 0.92rem;
  text-decoration: none;
  border: 1px solid transparent;
  transition: filter 0.15s ease, transform 0.15s ease;
}

.oauth-btn:hover {
  filter: brightness(1.08);
}

.oauth-btn:active {
  transform: scale(0.99);
}

.oauth-vk {
  background: #0077ff;
  border-color: rgba(255, 255, 255, 0.18);
}

.oauth-yandex {
  background: #fc3f1d;
  border-color: rgba(255, 255, 255, 0.18);
}

.oauth-sber {
  background: #21a038;
  border-color: rgba(255, 255, 255, 0.18);
}

.oauth-max {
  background: #6d5ef5;
  border-color: rgba(255, 255, 255, 0.18);
}
</style>
