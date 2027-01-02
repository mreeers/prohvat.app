<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '../services/api'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import TuningConfigEditor from '../components/TuningConfigEditor.vue'
import { compressImageFile } from '../utils/image'
import { friendlyApiError } from '../utils/errors'
import { Paperclip, AlertTriangle } from 'lucide-vue-next'

const router = useRouter()
const authStore = useAuthStore()

const brand = ref('')
const model = ref('')
const year = ref<number>(new Date().getFullYear())
const categoryId = ref('')
const categories = ref<any[]>([])
const odometerType = ref<number>(1)
const maintenanceInterval = ref<number>(1000)
const selectedFile = ref<File | null>(null)
const technicalConfigJson = ref('{}')
const submitting = ref(false)
const categoriesLoading = ref(true)
const errorMsg = ref('')

const selectedCategoryName = computed(() => {
  const cat = categories.value.find(c => c.id === categoryId.value)
  return cat ? cat.name : ''
})

onMounted(async () => {
  try {
    const res = await api.get('/vehicles/categories')
    categories.value = res.data || []
    if (categories.value.length > 0) categoryId.value = categories.value[0].id
  } catch (err) {
    console.error('Failed to load categories', err)
    errorMsg.value = friendlyApiError(err, 'Не удалось загрузить категории техники.')
  } finally {
    categoriesLoading.value = false
  }
})

const handleFileChange = async (e: Event) => {
  const input = e.target as HTMLInputElement
  if (input.files && input.files.length > 0) {
    selectedFile.value = await compressImageFile(input.files[0])
  }
}

const submit = async () => {
  errorMsg.value = ''
  if (submitting.value) return
  if (categoriesLoading.value || !categoryId.value) {
    errorMsg.value = 'Выберите категорию техники.'
    return
  }
  if (!brand.value.trim() || !model.value.trim()) {
    errorMsg.value = 'Укажите марку и модель техники.'
    return
  }
  submitting.value = true
  try {
    const formData = new FormData()
    formData.append('categoryId', categoryId.value)
    formData.append('brand', brand.value.trim())
    formData.append('model', model.value.trim())
    formData.append('year', year.value.toString())
    formData.append('odometerType', odometerType.value.toString())
    formData.append('maintenanceInterval', maintenanceInterval.value.toString())
    formData.append('technicalConfigJson', technicalConfigJson.value)
    if (selectedFile.value) {
      formData.append('image', selectedFile.value)
    }

    await api.post('/vehicles', formData, {
      headers: {
        'Content-Type': 'multipart/form-data',
        'Authorization': `Bearer ${authStore.token}`
      }
    })
    router.push('/garage')
  } catch (error: any) {
    console.error('Failed to create vehicle', error)
    errorMsg.value = friendlyApiError(error, 'Не удалось сохранить технику. Попробуйте ещё раз.')
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div class="new-vehicle-container">
    <div class="page-head">
      <button class="back-btn" @click="router.push('/garage')">← Гараж</button>
      <h2>Добавить технику</h2>
      <p class="subtitle">Заполните карточку — потом можно будет вести бортжурнал и настраивать тюнинг</p>
    </div>

    <form @submit.prevent="submit" class="glass-panel form-panel">
      <div class="form-row">
        <div class="form-group">
          <label>Категория</label>
          <select v-model="categoryId" required class="input-field" :disabled="categoriesLoading">
            <option v-if="categoriesLoading" value="">Загрузка категорий...</option>
            <option v-for="cat in categories" :key="cat.id" :value="cat.id">{{ cat.name }}</option>
          </select>
        </div>
        <div class="form-group">
          <label>Год выпуска</label>
          <input v-model.number="year" type="number" required min="1950" max="2035" class="input-field" />
        </div>
      </div>

      <div class="form-group">
        <label>Марка (например: KTM, Yamaha)</label>
        <input v-model="brand" type="text" required class="input-field" placeholder="KTM" />
      </div>

      <div class="form-group">
        <label>Модель (например: 300 EXC)</label>
        <input v-model="model" type="text" required class="input-field" placeholder="300 EXC" />
      </div>

      <div class="form-row">
        <div class="form-group">
          <label>Тип учёта пробега</label>
          <select v-model="odometerType" required class="input-field">
            <option :value="1">Километры</option>
            <option :value="2">Моточасы</option>
          </select>
        </div>
        <div class="form-group">
          <label>Интервал ТО ({{ odometerType === 1 ? 'км' : 'м/ч' }})</label>
          <input v-model.number="maintenanceInterval" type="number" required min="1" class="input-field" placeholder="Например: 15 или 1000" />
        </div>
      </div>

      <div class="form-group">
        <label>Фотография техники</label>
        <input type="file" accept="image/*" @change="handleFileChange" class="file-input" />
        <span v-if="selectedFile" class="file-hint">
          <Paperclip :size="14" :stroke-width="1.85" /> {{ selectedFile.name }}
        </span>
      </div>

      <TuningConfigEditor
        :initialConfigJson="technicalConfigJson"
        :categoryName="selectedCategoryName"
        :readOnly="false"
        @configUpdated="(json: string) => { technicalConfigJson = json }"
      />

      <div v-if="errorMsg" class="form-error">
        <AlertTriangle :size="15" :stroke-width="1.85" /> {{ errorMsg }}
      </div>

      <button type="submit" class="btn-primary save-btn" :disabled="submitting || categoriesLoading">
        {{ submitting ? 'Сохраняем...' : 'Сохранить технику' }}
      </button>
    </form>
  </div>
</template>

<style scoped>
.new-vehicle-container {
  padding: 16px 12px 84px;
  max-width: 640px;
  margin: 0 auto;
  color: var(--text-primary);
}

.page-head {
  margin-bottom: 14px;
}

.back-btn {
  background: none;
  border: none;
  color: var(--text-muted);
  font-size: 0.85rem;
  cursor: pointer;
  min-height: 44px;
  padding: 0 4px;
  font-family: var(--font-body);
}

.back-btn:hover {
  color: var(--accent-primary);
}

.page-head h2 {
  margin: 0 0 4px;
  font-size: 1.4rem;
}

.subtitle {
  margin: 0;
  color: var(--text-muted);
  font-size: 0.85rem;
}

.form-panel {
  padding: 18px;
  display: flex;
  flex-direction: column;
  gap: 14px;
  background: var(--bg-card, #141820);
}

.form-row {
  display: flex;
  gap: 12px;
}

.form-row .form-group {
  flex: 1;
  min-width: 0;
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.form-group label {
  font-size: 0.82rem;
  color: var(--text-muted);
  font-weight: 600;
}

.input-field {
  width: 100%;
  min-height: 44px;
  box-sizing: border-box;
  padding: 11px 12px;
  border-radius: 10px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: var(--bg-surface-elevated, #1c222e);
  color: #fff;
  font-family: var(--font-body);
  font-size: 0.92rem;
  outline: none;
}

.input-field:focus {
  border-color: var(--accent-primary);
}

.file-input {
  color: var(--text-muted);
  font-size: 0.82rem;
  max-width: 100%;
}

.file-hint {
  font-size: 0.78rem;
  color: var(--text-muted);
  overflow-wrap: anywhere;
}

.form-error {
  color: #fda29b;
  background: rgba(217, 45, 32, 0.15);
  border: 1px solid rgba(240, 68, 56, 0.35);
  padding: 10px 12px;
  border-radius: 8px;
  font-size: 0.85rem;
}

.save-btn {
  width: 100%;
  padding: 13px;
  font-size: 0.95rem;
}

.save-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

@media (max-width: 520px) {
  .new-vehicle-container {
    padding: 10px 10px 84px;
  }
  .form-row {
    flex-direction: column;
    gap: 14px;
  }
  .form-panel {
    padding: 14px;
  }
}
</style>
