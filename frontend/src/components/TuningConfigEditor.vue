<script setup lang="ts">
import { ref, onMounted, computed, watch } from 'vue'
import api from '../services/api'
import { useToast } from 'vue-toastification'
import {
  RefreshCw,
  Settings,
  Square,
  Zap,
  Shield,
  Circle,
  CircleDot,
  Wind,
  Snowflake,
  Mountain,
  SlidersHorizontal,
  Gauge,
  Link,
  Footprints,
  Ruler,
  Wrench,
  Bike,
  Car,
  Save
} from 'lucide-vue-next'

const props = defineProps<{
  vehicleId?: string
  initialConfigJson: string | null
  categoryName?: string
  readOnly?: boolean
}>()

const emit = defineEmits(['configUpdated', 'update:modelValue'])
const toast = useToast()

const config = ref<Record<string, string>>({})
const customPairs = ref<{ key: string; value: string }[]>([])
const saving = ref(false)

// Determine vehicle profile category
const detectedCategory = computed(() => {
  const name = (props.categoryName || '').toLowerCase()
  if (name.includes('классика') || name.includes('ваз') || name.includes('дрифт')) return 'drift'
  if (name.includes('эндуро') || name.includes('питбайк') || name.includes('кросс')) return 'enduro'
  if (name.includes('снегоход')) return 'snow'
  if (name.includes('сноуборд')) return 'snowboard'
  if (name.includes('горные лыжи') || name.includes('лыжи')) return 'alpine_ski'
  if (name.includes('велосипед') || name.includes('вело') || name.includes('mtb') || name.includes('гравий')) return 'bike'
  if (name.includes('ролик')) return 'skates'
  return 'general'
})

// Category presets
const categoryPresets = computed(() => {
  if (detectedCategory.value === 'drift') {
    return [
      {
        key: 'steering',
        label: 'Выворот подвески',
        icon: RefreshCw,
        options: ['Красноярский выворот', 'Рычаги Турботема Дрифт', 'Рычаги We Ride JL', 'Clubturbo Спец', 'Сток']
      },
      {
        key: 'differential',
        label: 'Блокировка редуктора',
        icon: Settings,
        options: ['Заварка редуктора 4.1', 'Заварка 4.3 (Тяговая)', 'Заварка 3.9 (Скоростная)', 'Дисковая 2-way', 'Винтовая Val-Racing', 'Сток']
      },
      {
        key: 'handbrake',
        label: 'Гидроручник',
        icon: Square,
        options: ['В контур с регулятором Wilwood', 'На отдельный суппорт', 'Горизонтальный Create Tech', 'Без гидроручника']
      },
      {
        key: 'engine',
        label: 'Двигатель / Питание',
        icon: Zap,
        options: ['1.6 Карбюратор Спорт', '1.6 Инжектор Чип', '16v 1.6 Шеснарь Атмо (130 л.с.)', '16v Шеснарь Турбо', 'Сток']
      },
      {
        key: 'chassis',
        label: 'Кузов / Безопасность',
        icon: Shield,
        options: ['Болтовой каркас Clubturbo + ковши', 'Распорки стаканов + пружины Нива', 'Амортизаторы SS20 Шоссе', 'Сток']
      }
    ]
  }

  if (detectedCategory.value === 'enduro') {
    return [
      {
        key: 'suspension',
        label: 'Подвеска',
        icon: CircleDot,
        options: ['WP XACT Pro (тюнинг клапанов)', 'KYB Factory', 'WP Xplor стандарт', 'Ревавлинг клапанов', 'Сток']
      },
      {
        key: 'protection',
        label: 'Защита',
        icon: Shield,
        options: ['Комплект Арма (радиаторы + картер)', 'Защита радиаторов Hard Glide', 'Пластиковая защита Acerbis', 'Сток']
      },
      {
        key: 'tires',
        label: 'Шины и муссы',
        icon: Circle,
        options: ['Mitas 754 + Tubliss', 'Michelin Enduro Medium + Mousse', 'Kenda Gauntlet + камеры 4mm', 'Сток']
      },
      {
        key: 'exhaust',
        label: 'Выхлопная система',
        icon: Wind,
        options: ['FMF Titanium Powercore', 'Akrapovic Racing Line', 'HGS Exhaust', 'Стоковый резонатор']
      },
      {
        key: 'fuel',
        label: 'Топливная система',
        icon: Zap,
        options: ['TPI инжектор + прошивка TSP', 'Keihin PWK 38', 'Mikuni TMX', 'Сток']
      }
    ]
  }

  if (detectedCategory.value === 'snow') {
    return [
      {
        key: 'track',
        label: 'Гусеница / Зацеп',
        icon: Snowflake,
        options: ['Зацеп 3.0" (76 мм) PowderMax', 'Зацеп 2.6" (66 мм) универсал', 'Сток']
      },
      {
        key: 'skis',
        label: 'Лыжи',
        icon: Mountain,
        options: ['Blade DS+ горные', 'Curve XS', 'Сток']
      },
      {
        key: 'bumpers',
        label: 'Бамперы и защита',
        icon: Shield,
        options: ['Усиленный экспедиционный бампер Voevoda', 'Защита радиатора и днища', 'Сток']
      },
      {
        key: 'riser',
        label: 'Проставка руля',
        icon: SlidersHorizontal,
        options: ['Наклонная проставка 165 мм', 'Сток']
      }
    ]
  }

  if (detectedCategory.value === 'snowboard') {
    return [
      {
        key: 'board',
        label: 'Доска (бренд / ростовка)',
        icon: Snowflake,
        options: ['Burton Custom 156', 'Jones Mountain Twin 157', 'Capita DOA 155', 'Ride Warpig 154', 'Другая модель']
      },
      {
        key: 'stiffness',
        label: 'Жёсткость',
        icon: Gauge,
        options: ['Мягкая (3/10)', 'Средняя (5/10)', 'Жёсткая (7/10)', 'Экстрим (9/10)']
      },
      {
        key: 'bindings',
        label: 'Крепления',
        icon: Link,
        options: ['Union Force', 'Burton Cartel', 'Now Select Pro', 'Flow NX2', 'Сток']
      },
      {
        key: 'boots',
        label: 'Ботинки',
        icon: Footprints,
        options: ['Burton Photon', 'Deeluxe ID', 'Nitro Team', 'ThirtyTwo TM-2', 'Сток']
      },
      {
        key: 'stance',
        label: 'Стойка / углы',
        icon: Ruler,
        options: ['Регуляр +15° / -6°', 'Гуфи +15° / -6°', 'Регуляр +18° / -9°', 'Гуфи +18° / -9°', 'Стойка по центру']
      },
      {
        key: 'service',
        label: 'Сервис (парафин / канты)',
        icon: Wrench,
        options: ['Парафин Swix Universal', 'Парафин + заточка кантов', 'Структура под снег', 'Свежий сервис']
      }
    ]
  }

  if (detectedCategory.value === 'alpine_ski') {
    return [
      {
        key: 'skis',
        label: 'Лыжи (ростовка / талия)',
        icon: Mountain,
        options: ['Atomic Bent 100 180', 'Rossignol Sender 104 186', 'Faction Prodigy 2.0 178', 'Salomon QST 99 181', 'Другая модель']
      },
      {
        key: 'bindings',
        label: 'Крепления (DIN)',
        icon: Link,
        options: ['Marker Griffon 13', 'Tyrolia Attack 14', 'Look Pivot 15', 'Salomon STH2 13', 'Сток']
      },
      {
        key: 'boots',
        label: 'Ботинки',
        icon: Footprints,
        options: ['Tecnica Cochise 120', 'Salomon S/Pro 120', 'Dalbello Panterra 120', 'Full Tilt First Chair', 'Сток']
      },
      {
        key: 'avalanche',
        label: 'Лавинное снаряжение',
        icon: Shield,
        options: ['Трансивер + щуп + лопата', 'ABS / JetForce рюкзак', 'Лавинный датчик', 'Нет']
      }
    ]
  }

  if (detectedCategory.value === 'bike') {
    return [
      {
        key: 'discipline',
        label: 'Тип (MTB / Эндуро / Гравий / Шоссе)',
        icon: Bike,
        options: ['MTB даункантри', 'MTB эндуро', 'Гравий', 'Шоссе']
      },
      {
        key: 'fork',
        label: 'Вилка / амортизатор',
        icon: CircleDot,
        options: ['RockShox Pike Ultimate', 'Fox Factory 36', 'RockShox Lyrik', 'Fox Float X', 'Жёсткая вилка']
      },
      {
        key: 'drivetrain',
        label: 'Трансмиссия',
        icon: Settings,
        options: ['SRAM GX Eagle AXS', 'SRAM GX Eagle', 'Shimano XT M8100', 'Shimano Deore', 'SRAM Rival 1x12']
      },
      {
        key: 'brakes',
        label: 'Тормоза',
        icon: Square,
        options: ['SRAM Code RSC', 'SRAM Level TL', 'Shimano XT 4-поршневые', 'Shimano Deore', 'Magura MT7']
      },
      {
        key: 'tires',
        label: 'Покрышки / бескамерка',
        icon: Circle,
        options: ['Maxxis Minion DHF + High Roller II', 'Schwalbe Nobby Nic', 'Vittoria Mezcal / Barzo', 'Panaracer GravelKing', 'Бескамерка Tubeless']
      }
    ]
  }

  if (detectedCategory.value === 'skates') {
    return [
      {
        key: 'style',
        label: 'Стиль (Фрискейт / Агрессив / Спид)',
        icon: Footprints,
        options: ['Фрискейт', 'Агрессив', 'Спид', 'Фигурное катание', 'Прогулочный']
      },
      {
        key: 'frame',
        label: 'Рама',
        icon: Wrench,
        options: ['Алюминиевая', 'Карбон', 'Композит', 'Сток']
      },
      {
        key: 'wheels',
        label: 'Колёса (диаметр / жёсткость)',
        icon: Circle,
        options: ['84 мм / 84A', '80 мм / 82A', '72 мм / 86A', '110 мм / 88A']
      },
      {
        key: 'bearings',
        label: 'Подшипники',
        icon: Settings,
        options: ['ILQ-9', 'ILQ-7', 'ABEC-7', 'ABEC-9', 'Керамика']
      }
    ]
  }

  return []
})

const parseInitial = () => {
  if (!props.initialConfigJson) {
    config.value = {}
    customPairs.value = []
    return
  }

  try {
    const parsed = JSON.parse(props.initialConfigJson)
    config.value = { ...parsed }
    
    // Separate standard keys from custom keys
    const presetKeys = new Set(categoryPresets.value.map(p => p.key))
    const extra: { key: string; value: string }[] = []
    
    Object.keys(parsed).forEach(k => {
      if (!presetKeys.has(k)) {
        extra.push({ key: k, value: parsed[k] })
      }
    })
    customPairs.value = extra
  } catch (e) {
    console.error('Invalid JSON config', e)
    config.value = {}
  }
}

onMounted(() => {
  parseInitial()
})

watch(() => props.initialConfigJson, () => {
  parseInitial()
})

const addCustomPair = () => {
  customPairs.value.push({ key: '', value: '' })
}

const removeCustomPair = (index: number) => {
  customPairs.value.splice(index, 1)
}

const selectPresetOption = (key: string, option: string) => {
  if (props.readOnly) return
  if (config.value[key] === option) {
    delete config.value[key]
  } else {
    config.value[key] = option
  }
}

const getFullConfigObject = () => {
  const result: Record<string, string> = { ...config.value }
  customPairs.value.forEach(p => {
    if (p.key.trim() && p.value.trim()) {
      result[p.key.trim()] = p.value.trim()
    }
  })
  return result
}

const saveConfig = async () => {
  if (!props.vehicleId) {
    const json = JSON.stringify(getFullConfigObject())
    emit('configUpdated', json)
    emit('update:modelValue', json)
    return
  }

  if (saving.value) return
  saving.value = true
  try {
    const configObj = getFullConfigObject()
    const jsonString = JSON.stringify(configObj)

    await api.put(`/vehicles/${props.vehicleId}/config`, {
      technicalConfigJson: jsonString
    })

    toast.success('Конфиг тюнинга успешно сохранён!')
    emit('configUpdated', jsonString)
  } catch (err) {
    console.error('Failed to save config', err)
    toast.error('Не удалось сохранить конфигуратор. Попробуйте ещё раз.')
  } finally {
    saving.value = false
  }
}

const hasActiveSpecs = computed(() => {
  return Object.keys(getFullConfigObject()).length > 0
})

const KNOWN_SPEC_LABELS: Record<string, string> = {
  steering: 'Выворот подвески',
  suspension: 'Подвеска',
  protection: 'Защита',
  tires: 'Шины и муссы',
  exhaust: 'Выхлопная система',
  fuel: 'Топливная система',
  track: 'Гусеница / Зацеп',
  skis: 'Лыжи',
  bumpers: 'Бамперы и защита',
  riser: 'Проставка руля',
  board: 'Доска (бренд / ростовка)',
  stiffness: 'Жёсткость',
  bindings: 'Крепления',
  boots: 'Ботинки',
  stance: 'Стойка / углы',
  service: 'Сервис (парафин / канты)',
  avalanche: 'Лавинное снаряжение',
  discipline: 'Тип (MTB / Эндуро / Гравий / Шоссе)',
  fork: 'Вилка / амортизатор',
  drivetrain: 'Трансмиссия',
  brakes: 'Тормоза',
  style: 'Стиль (Фрискейт / Агрессив / Спид)',
  frame: 'Рама',
  wheels: 'Колёса (диаметр / жёсткость)',
  bearings: 'Подшипники',
  differential: 'Блокировка редуктора',
  handbrake: 'Гидроручник',
  engine: 'Двигатель / Питание',
  chassis: 'Кузов / Безопасность'
}

const categoryIcon = computed(() => {
  switch (detectedCategory.value) {
    case 'drift': return Car
    case 'enduro': return Bike
    case 'snow': return Snowflake
    case 'snowboard': return Snowflake
    case 'alpine_ski': return Mountain
    case 'bike': return Bike
    case 'skates': return Footprints
    default: return Wrench
  }
})

const presetLabel = (key: string) => {
  const preset = categoryPresets.value.find((p: any) => p.key === key)
  if (preset?.label) return preset.label
  return KNOWN_SPEC_LABELS[key] || 'Характеристика'
}

const displayValue = (value: string) => {
  const raw = String(value ?? '').trim()
  if (!raw) return '—'
  const lower = raw.toLowerCase()
  if (lower === 'stock' || lower === 'сток') return 'Сток'
  return raw
}
</script>

<template>
  <div class="tuning-configurator glass-panel">
    <div class="header-row">
      <div class="title-wrap">
        <span class="category-icon">
          <component :is="categoryIcon" :size="26" :stroke-width="1.85" />
        </span>
        <div>
          <h3>Тюнинг-Конфигуратор</h3>
          <p class="subtitle">Спек-лист техники и снаряжения для выездов</p>
        </div>
      </div>
      <div v-if="!readOnly" class="header-actions">
        <button class="btn-save-sm" :disabled="saving" @click="saveConfig">
          <Save :size="15" :stroke-width="1.85" />
          {{ saving ? 'Сохранение...' : 'Сохранить' }}
        </button>
      </div>
    </div>

    <!-- Category Preset Options -->
    <div v-if="categoryPresets.length > 0" class="presets-section">
      <div v-for="preset in categoryPresets" :key="preset.key" class="preset-group">
        <div class="preset-label">
          <span class="preset-icon">
            <component :is="preset.icon" :size="16" :stroke-width="1.85" />
          </span>
          <strong>{{ preset.label }}</strong>
          <span v-if="config[preset.key]" class="current-badge">
            {{ config[preset.key] }}
          </span>
        </div>

        <div v-if="!readOnly" class="options-chips">
          <button
            v-for="opt in preset.options"
            :key="opt"
            type="button"
            class="chip-btn"
            :class="{ active: config[preset.key] === opt }"
            @click="selectPresetOption(preset.key, opt)"
          >
            {{ opt }}
          </button>
        </div>
      </div>
    </div>

    <!-- Read-only View of Active Specs -->
    <div v-if="readOnly && hasActiveSpecs" class="specs-grid">
      <div
        v-for="(val, key) in getFullConfigObject()"
        :key="key"
        class="spec-card glass-panel"
      >
        <span class="spec-name">{{ presetLabel(String(key)) }}:</span>
        <span class="spec-value">{{ displayValue(String(val)) }}</span>
      </div>
    </div>

    <div v-else-if="readOnly && !hasActiveSpecs" class="empty-specs">
      Конфиг тюнинга пока не заполнен владельцем техники.
    </div>

    <!-- Custom Key-Value Pairs when editing -->
    <div v-if="!readOnly" class="custom-section">
      <div class="custom-header">
        <h4>Дополнительные доработки</h4>
        <button type="button" class="btn-add-param" @click="addCustomPair">+ Добавить узел</button>
      </div>

      <div v-if="customPairs.length === 0" class="no-custom">
        Нет дополнительных узлов. Нажмите «+ Добавить узел», чтобы указать нестандартные детали.
      </div>

      <div v-for="(pair, idx) in customPairs" :key="idx" class="custom-row">
        <input
          v-model="pair.key"
          placeholder="Узел (напр: Сцепление)"
          class="custom-input"
        />
        <span class="sep">—</span>
        <input
          v-model="pair.value"
          placeholder="Деталь (напр: Усиленная корзина Barnett)"
          class="custom-input full-flex"
        />
        <button type="button" class="btn-del" @click="removeCustomPair(idx)">×</button>
      </div>

      <div class="bottom-actions">
        <button
          type="button"
          class="btn-save-primary"
          :disabled="saving"
          @click="saveConfig"
        >
          {{ saving ? 'Сохранение...' : 'Сохранить спек-лист' }}
        </button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.tuning-configurator {
  padding: 22px;
  border-radius: 16px;
  background: rgba(26, 26, 36, 0.7);
  border: 1px solid rgba(255, 255, 255, 0.08);
  margin: 20px 0;
}

.header-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
  padding-bottom: 14px;
  margin-bottom: 18px;
}

.title-wrap {
  display: flex;
  align-items: center;
  gap: 12px;
}

.category-icon {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  color: var(--accent-primary);
  line-height: 0;
  background: rgba(255, 255, 255, 0.05);
  padding: 8px 12px;
  border-radius: 12px;
}

.preset-icon {
  display: inline-flex;
  align-items: center;
  color: var(--accent-primary);
  line-height: 0;
}

.title-wrap h3 {
  margin: 0;
  font-size: 1.15rem;
  color: #fff;
  font-weight: 700;
}

.subtitle {
  margin: 4px 0 0;
  font-size: 0.85rem;
  color: #9aa0a6;
}

.presets-section {
  display: flex;
  flex-direction: column;
  gap: 16px;
  margin-bottom: 22px;
}

.preset-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.preset-label {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 0.95rem;
  color: #e0e0e0;
}

.current-badge {
  font-size: 0.8rem;
  background: color-mix(in srgb, var(--accent-primary) 20%, transparent);
  color: var(--accent-primary);
  border: 1px solid color-mix(in srgb, var(--accent-primary) 35%, transparent);
  padding: 2px 8px;
  border-radius: 20px;
  margin-left: 6px;
}

.options-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.chip-btn {
  padding: 6px 14px;
  background: rgba(255, 255, 255, 0.04);
  border: 1px solid rgba(255, 255, 255, 0.1);
  border-radius: 20px;
  color: #ccc;
  font-size: 0.85rem;
  cursor: pointer;
  transition: all 0.2s ease;
}

.chip-btn.active {
  background: var(--accent-primary);
  color: #11151d;
  border-color: var(--accent-primary);
  box-shadow: 0 4px 12px color-mix(in srgb, var(--accent-primary) 35%, transparent);
  font-weight: 700;
  font-size: 0.85rem;
  cursor: pointer;
  transition: all 0.2s ease;
}

.chip-btn:hover {
  background: rgba(255, 255, 255, 0.1);
  color: #fff;
  border-color: rgba(255, 255, 255, 0.25);
}

.chip-btn.active:hover {
  color: #11151d;
  filter: brightness(1.06);
}

.specs-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
  gap: 12px;
}

.spec-card {
  padding: 12px 14px;
  border-radius: 10px;
  background: rgba(255, 255, 255, 0.03);
  border: 1px solid rgba(255, 255, 255, 0.07);
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.spec-name {
  font-size: 0.78rem;
  color: #888;
  text-transform: uppercase;
  letter-spacing: 0.5px;
}

.spec-value {
  font-size: 0.95rem;
  color: #fff;
  font-weight: 500;
}

.empty-specs {
  color: #888;
  font-size: 0.9rem;
  font-style: italic;
  padding: 10px 0;
}

.custom-section {
  border-top: 1px solid rgba(255, 255, 255, 0.08);
  padding-top: 16px;
}

.custom-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 12px;
}

.custom-header h4 {
  margin: 0;
  font-size: 0.95rem;
  color: #ddd;
}

.btn-add-param {
  background: rgba(255, 255, 255, 0.06);
  border: 1px solid rgba(255, 255, 255, 0.15);
  color: #eee;
  padding: 5px 12px;
  border-radius: 8px;
  font-size: 0.8rem;
  cursor: pointer;
}

.btn-add-param:hover {
  background: rgba(255, 255, 255, 0.12);
}

.no-custom {
  color: #777;
  font-size: 0.85rem;
  margin-bottom: 12px;
}

.custom-row {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 10px;
}

.custom-input {
  padding: 8px 12px;
  background: rgba(0, 0, 0, 0.35);
  border: 1px solid rgba(255, 255, 255, 0.12);
  border-radius: 8px;
  color: #fff;
  font-size: 0.88rem;
}

.custom-input.full-flex {
  flex: 1;
}

.sep {
  color: #666;
}

.btn-del {
  background: rgba(239, 68, 68, 0.2);
  color: #ef4444;
  border: 1px solid rgba(239, 68, 68, 0.3);
  border-radius: 8px;
  width: 32px;
  height: 32px;
  cursor: pointer;
  font-size: 1.1rem;
  display: flex;
  align-items: center;
  justify-content: center;
}

.btn-del:hover {
  background: rgba(239, 68, 68, 0.4);
}

.bottom-actions {
  display: flex;
  justify-content: flex-end;
  margin-top: 16px;
}

.btn-save-primary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
  padding: 10px 24px;
  background: var(--accent-primary);
  border: none;
  border-radius: 10px;
  color: #11151d;
  font-weight: 700;
  cursor: pointer;
  box-shadow: 0 4px 14px color-mix(in srgb, var(--accent-primary) 30%, transparent);
}

.btn-save-sm {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  padding: 7px 14px;
  background: color-mix(in srgb, var(--accent-primary) 15%, transparent);
  border: 1px solid color-mix(in srgb, var(--accent-primary) 35%, transparent);
  color: var(--accent-primary);
  border-radius: 8px;
  cursor: pointer;
  font-size: 0.85rem;
  font-weight: 600;
}

@media (max-width: 768px) {
  .tuning-configurator { padding: 14px; }
  .header-row { flex-wrap: wrap; gap: 10px; }
  .chip-btn, .btn-add-param, .btn-save-sm, .btn-save-primary { min-height: 40px; }
  .btn-del { width: 44px; height: 44px; flex-shrink: 0; }
  .custom-input, .custom-row select { min-height: 44px; box-sizing: border-box; }
  .custom-row { flex-wrap: wrap; }
  .custom-input { flex: 1 1 140px; min-width: 0; }
  .custom-input.full-flex { flex: 1 1 160px; }
  .custom-header {
    flex-wrap: wrap;
    gap: 8px;
  }

  .custom-row {
    flex-wrap: wrap;
    gap: 8px;
  }

  .custom-input {
    flex: 1 1 100%;
    width: 100%;
    min-width: 0;
    box-sizing: border-box;
  }

  .custom-input.full-flex {
    flex: 1 1 100%;
  }

  .custom-row .sep {
    display: none;
  }

  .btn-del {
    margin-left: auto;
    flex-shrink: 0;
  }

  .bottom-actions {
    justify-content: stretch;
  }

  .btn-save-primary {
    width: 100%;
  }
}

.btn-save-sm:hover {
  background: color-mix(in srgb, var(--accent-primary) 25%, transparent);
}
</style>
