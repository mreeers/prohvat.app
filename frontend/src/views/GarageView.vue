<script setup lang="ts">
import { ref, onMounted } from 'vue'
import api from '../services/api'
import { useRouter } from 'vue-router'
import { resolveMediaUrl } from '../config/env'
import { friendlyApiError } from '../utils/errors'
import { Bike, Map as MapIcon, AlertTriangle, Zap } from 'lucide-vue-next'

const router = useRouter()
const vehicles = ref<any[]>([])
const loading = ref(true)
const loadError = ref('')

const fetchVehicles = async () => {
  loading.value = true
  loadError.value = ''
  try {
    const response = await api.get('/vehicles/my')
    vehicles.value = Array.isArray(response.data) ? response.data : []
  } catch (error) {
    console.error('Failed to load garage', error)
    loadError.value = friendlyApiError(error, 'Не удалось загрузить гараж')
  } finally {
    loading.value = false
  }
}

const getTopSpecs = (configJson: string | null) => {
  if (!configJson) return []
  try {
    const obj = JSON.parse(configJson)
    return Object.values(obj).slice(0, 3) as string[]
  } catch {
    return []
  }
}

onMounted(() => {
  fetchVehicles()
})
</script>

<template>
  <div class="garage-container">
    <div class="garage-header">
      <div>
        <h2><Bike :size="22" :stroke-width="1.85" /> Мой гараж</h2>
        <p class="garage-subtitle">Бортжурналы, тюнинг и история обслуживания техники</p>
      </div>
      <button class="btn-add-vehicle" @click="router.push('/garage/new')">+ Добавить технику</button>
    </div>

    <div v-if="loading" class="loading-state">Загрузка гаража...</div>

    <div v-else-if="loadError" class="empty-garage glass-panel">
      <div class="empty-icon"><AlertTriangle :size="38" :stroke-width="1.6" /></div>
      <h3>Не удалось загрузить гараж</h3>
      <p>{{ loadError }}</p>
      <div class="empty-actions">
        <button class="btn-primary" @click="fetchVehicles">Повторить</button>
      </div>
    </div>

    <div v-else-if="vehicles.length === 0" class="empty-garage glass-panel">
      <div class="empty-icon"><Bike :size="38" :stroke-width="1.6" /></div>
      <h3>В гараже пока нет техники</h3>
      <p>Добавьте свой мотоцикл, снегоход или квадроцикл — и ведите бортжурнал с историей пробега и ТО.</p>
      <div class="empty-actions">
        <button class="btn-primary" @click="router.push('/garage/new')">+ Добавить технику</button>
        <router-link to="/" class="btn-secondary">
          <MapIcon :size="16" :stroke-width="1.85" /> Открыть карту и найти компанию
        </router-link>
      </div>
    </div>

    <div v-else class="vehicle-grid">
      <div
        v-for="vehicle in vehicles"
        :key="vehicle.id"
        class="vehicle-card glass-panel"
        @click="router.push(`/garage/${vehicle.id}`)"
      >
        <div class="card-img-wrap">
          <img
            v-if="vehicle.imageUrl"
            :src="resolveMediaUrl(vehicle.imageUrl)"
            :alt="`${vehicle.brand} ${vehicle.model}`"
            class="card-img"
          />
          <div v-else class="card-img-placeholder"><Bike :size="34" :stroke-width="1.6" /></div>
          <span class="card-category-badge">{{ vehicle.categoryName }}</span>
        </div>

        <div class="card-body">
          <h3 class="card-title">{{ vehicle.brand }} {{ vehicle.model }}</h3>
          <div class="card-meta">
            <span>{{ vehicle.year }} г.в.</span>
            <span class="dot">•</span>
            <span class="metrics-badge">
              {{ vehicle.currentMetricsValue }} {{ vehicle.odometerType === 2 ? 'м/ч' : 'км' }}
            </span>
          </div>

          <div v-if="getTopSpecs(vehicle.technicalConfigJson).length > 0" class="tuning-chips">
            <span
              v-for="(spec, i) in getTopSpecs(vehicle.technicalConfigJson)"
              :key="i"
              class="tuning-badge"
            >
              <Zap :size="13" :stroke-width="1.85" /> {{ spec }}
            </span>
          </div>
        </div>
      </div>

      <div class="vehicle-card add-card glass-panel" @click="router.push('/garage/new')">
        <div class="plus-icon">+</div>
        <p>Добавить технику</p>
      </div>
    </div>
  </div>
</template>

<style scoped>
.garage-container {
  padding: 16px 12px 24px;
  max-width: 1100px;
  margin: 0 auto;
  color: var(--text-primary);
}

.garage-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
  margin-bottom: 18px;
  flex-wrap: wrap;
}

.garage-header h2 {
  display: flex;
  align-items: center;
  gap: 9px;
  font-size: 1.4rem;
  margin: 0;
  color: #fff;
}

.garage-subtitle {
  margin: 4px 0 0;
  color: var(--text-muted);
  font-size: 0.82rem;
}

.btn-add-vehicle {
  padding: 10px 16px;
  background: var(--accent-primary);
  border: none;
  border-radius: 10px;
  color: #fff;
  font-weight: 700;
  font-size: 0.86rem;
  cursor: pointer;
  white-space: nowrap;
}

.vehicle-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
  gap: 14px;
}

.vehicle-card {
  border-radius: 14px;
  overflow: hidden;
  cursor: pointer;
  transition: transform 0.2s ease, border-color 0.2s ease;
  background: var(--bg-card, #141820);
  border: 1px solid rgba(255, 255, 255, 0.1);
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.vehicle-card:hover {
  transform: translateY(-3px);
  border-color: rgba(255, 90, 31, 0.45);
}

.card-img-wrap {
  position: relative;
  width: 100%;
  height: 160px;
  background: #11151d;
  overflow: hidden;
}

.card-img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.card-img-placeholder {
  width: 100%;
  height: 100%;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 3rem;
  background: rgba(255, 255, 255, 0.03);
}

.card-category-badge {
  position: absolute;
  top: 10px;
  left: 10px;
  background: rgba(11, 14, 19, 0.88);
  padding: 4px 10px;
  border-radius: 999px;
  font-size: 0.72rem;
  color: #fff;
  border: 1px solid rgba(255, 255, 255, 0.14);
}

.card-body {
  padding: 14px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  flex: 1;
}

.card-title {
  margin: 0;
  font-size: 1.05rem;
  color: #fff;
  font-weight: 800;
  overflow-wrap: anywhere;
}

.card-meta {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 0.82rem;
  color: var(--text-muted);
  flex-wrap: wrap;
}

.metrics-badge {
  color: var(--accent-primary);
  font-weight: 700;
}

.tuning-chips {
  display: flex;
  flex-direction: column;
  gap: 5px;
  margin-top: 2px;
}

.tuning-badge {
  font-size: 0.73rem;
  background: var(--bg-surface-elevated, #1c222e);
  border: 1px solid rgba(255, 255, 255, 0.08);
  padding: 3px 8px;
  border-radius: 6px;
  color: #d0d5dd;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.add-card {
  min-height: 220px;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  border: 1px dashed rgba(255, 255, 255, 0.22);
  background: rgba(255, 255, 255, 0.02);
}

.plus-icon {
  font-size: 3rem;
  color: var(--accent-primary);
  line-height: 1;
  margin-bottom: 6px;
}

.add-card p {
  margin: 0;
  color: var(--text-muted);
  font-size: 0.9rem;
}

.loading-state {
  text-align: center;
  padding: 36px 12px;
  color: var(--text-muted);
}

.empty-garage {
  padding: 36px 18px;
  text-align: center;
}

.empty-icon {
  font-size: 3rem;
  margin-bottom: 10px;
}

.empty-garage h3 {
  margin: 0 0 8px;
  font-size: 1.15rem;
}

.empty-garage p {
  margin: 0 auto 18px;
  max-width: 460px;
  color: var(--text-muted);
  font-size: 0.9rem;
}

.empty-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
  justify-content: center;
}

.btn-primary,
.btn-secondary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  text-decoration: none;
  border-radius: 10px;
  padding: 11px 16px;
  font-weight: 700;
  font-size: 0.88rem;
  cursor: pointer;
}

.btn-primary {
  background: var(--accent-primary);
  color: #fff;
  border: none;
}

.btn-secondary {
  background: var(--bg-surface-elevated, #1c222e);
  color: var(--text-primary);
  border: 1px solid rgba(255, 255, 255, 0.14);
}

@media (max-width: 480px) {
  .garage-container {
    padding: 10px 10px 20px;
  }
  .card-img-placeholder,
.empty-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  color: var(--text-muted);
}

.vehicle-card .btn-secondary,
.empty-garage .btn-secondary {
  display: inline-flex;
  align-items: center;
  gap: 7px;
}

.tuning-badge {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.btn-add-vehicle, .btn-primary, .btn-secondary { min-height: 44px; }
  .vehicle-grid {
    grid-template-columns: 1fr;
  }
  .garage-header {
    align-items: flex-start;
  }
  .btn-add-vehicle {
    width: 100%;
  }
}
</style>
