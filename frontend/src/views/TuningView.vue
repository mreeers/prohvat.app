<script setup lang="ts">
import { ref, onMounted, watch } from 'vue'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { useToast } from "vue-toastification"
import { friendlyApiError } from '../utils/errors'
import { AlertTriangle, ShoppingCart } from 'lucide-vue-next'

const authStore = useAuthStore()
const toast = useToast()
const categories = ref<any[]>([])
const selectedCategoryId = ref('')
const parts = ref<any[]>([])
const loading = ref(false)
const categoriesLoading = ref(true)
const loadError = ref('')
const submitting = ref(false)

const showAddForm = ref(false)
const newPartName = ref('')
const newVendorCode = ref('')
const newMarketplaceLink = ref('')

onMounted(async () => {
  try {
    const res = await api.get('/vehicles/categories')
    categories.value = res.data || []
    if (categories.value.length > 0) {
      selectedCategoryId.value = categories.value[0].id
    }
  } catch (err) {
    console.error("Failed to load categories", err)
    loadError.value = friendlyApiError(err, 'Не удалось загрузить категории техники')
  } finally {
    categoriesLoading.value = false
  }
})

watch(selectedCategoryId, async (newVal) => {
  if (newVal) {
    await fetchParts(newVal)
  }
})

const fetchParts = async (categoryId: string) => {
  loading.value = true
  loadError.value = ''
  try {
    const res = await api.get(`/parts?categoryId=${categoryId}`)
    parts.value = Array.isArray(res.data) ? res.data : []
  } catch (err) {
    console.error("Failed to fetch parts", err)
    parts.value = []
    loadError.value = friendlyApiError(err, 'Не удалось загрузить список деталей')
  } finally {
    loading.value = false
  }
}

const submitNewPart = async () => {
  if (submitting.value) return
  if (!authStore.isAuthenticated()) {
    toast.error("Войдите в аккаунт, чтобы добавить деталь")
    return
  }
  if (!newPartName.value.trim()) {
    toast.error("Укажите название детали")
    return
  }

  submitting.value = true
  try {
    await api.post('/parts', {
      vehicleCategoryId: selectedCategoryId.value,
      partName: newPartName.value.trim(),
      vendorCode: newVendorCode.value.trim(),
      marketplaceLink: newMarketplaceLink.value.trim()
    })
    newPartName.value = ''
    newVendorCode.value = ''
    newMarketplaceLink.value = ''
    showAddForm.value = false
    toast.success("Деталь добавлена!")
    await fetchParts(selectedCategoryId.value)
  } catch (err) {
    console.error("Failed to add part", err)
    toast.error(friendlyApiError(err, "Не удалось добавить деталь"))
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div class="tuning-container">
    <h2>База Тюнинга и Запчастей</h2>
    <p>Народная база проверенных запчастей и тюнинга. Выберите класс техники.</p>
    
    <div class="category-selector glass-panel">
      <select v-model="selectedCategoryId" class="input-field" :disabled="categoriesLoading">
        <option v-if="categoriesLoading" value="">Загрузка категорий...</option>
        <option v-for="cat in categories" :key="cat.id" :value="cat.id">{{ cat.name }}</option>
      </select>
      <button v-if="authStore.isAuthenticated()" @click="showAddForm = !showAddForm" class="btn-primary" style="margin-left: 10px;">
        + Добавить Деталь
      </button>
    </div>

    <form v-if="showAddForm" @submit.prevent="submitNewPart" class="glass-panel form-panel">
      <div class="form-group">
        <label>Название детали (например: Защита радиатора ARMA)</label>
        <input v-model="newPartName" type="text" required class="input-field" />
      </div>
      <div class="form-group">
        <label>Артикул / Партномер (Опционально)</label>
        <input v-model="newVendorCode" type="text" class="input-field" />
      </div>
      <div class="form-group">
        <label>Ссылка на магазин (Опционально)</label>
        <input v-model="newMarketplaceLink" type="url" class="input-field" placeholder="https://ozon.ru/..." />
      </div>
      <button type="submit" class="btn-primary" :disabled="submitting">
        {{ submitting ? 'Сохранение...' : 'Сохранить деталь в базу' }}
      </button>
    </form>

    <div v-if="loading" class="spinner"></div>
    <div v-else-if="loadError" class="no-data error-text">
      <AlertTriangle :size="16" :stroke-width="1.85" /> {{ loadError }}
    </div>
    <div v-else class="parts-grid">
      <div v-for="part in parts" :key="part.id" class="part-card glass-panel">
        <h3>{{ part.partName }}</h3>
        <p v-if="part.vendorCode"><strong>Артикул:</strong> {{ part.vendorCode }}</p>
        <a v-if="part.marketplaceLink" :href="part.marketplaceLink" target="_blank" rel="noopener noreferrer" class="shop-link">
          Где купить? <ShoppingCart :size="15" :stroke-width="1.85" />
        </a>
      </div>
      <div v-if="parts.length === 0" class="no-data">
        В этой категории еще нет добавленных деталей. Станьте первым!
      </div>
    </div>
  </div>
</template>

<style scoped>
.tuning-container { padding: 16px 20px 24px; max-width: 1000px; margin: 0 auto; color: var(--text-primary); }
.category-selector { padding: 15px; border-radius: 12px; margin: 20px 0; display: flex; align-items: center; gap: 10px; }
.input-field { padding: 10px; min-height: 44px; box-sizing: border-box; border-radius: 8px; border: 1px solid rgba(255,255,255,0.2); background: rgba(0,0,0,0.5); color: white; outline: none; flex: 1; }
.form-panel { padding: 25px; border-radius: 12px; margin-bottom: 20px; }
.form-group { margin-bottom: 15px; display: flex; flex-direction: column; gap: 5px; }
.parts-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); gap: 20px; margin-top: 20px; }
.part-card { padding: 20px; border-radius: 12px; transition: transform 0.2s; display: flex; flex-direction: column; gap: 10px; }
.part-card:hover { transform: translateY(-3px); }
.part-card h3 { color: var(--accent-primary); margin: 0; }
.error-text { display: inline-flex; align-items: center; justify-content: center; gap: 7px; }
.shop-link { gap: 6px; }
.shop-link:hover { text-decoration: underline; }
.no-data { padding: 20px; color: rgba(255,255,255,0.5); text-align: center; grid-column: 1 / -1; }
.error-text { color: #fda29b; }
.btn-primary { min-height: 44px; padding: 10px 16px; border-radius: 9px; border: none; background: var(--accent-primary); color: #fff; font-weight: 700; cursor: pointer; }
.btn-primary:disabled { opacity: 0.55; cursor: wait; }
@media (max-width: 768px) {
  .tuning-container { padding: 12px 12px 20px; }
  .category-selector { flex-wrap: wrap; }
  .category-selector .btn-primary { margin-left: 0 !important; width: 100%; }
  .form-panel { padding: 16px; }
  .parts-grid { grid-template-columns: 1fr; }
}
</style>
