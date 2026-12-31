import { defineStore } from 'pinia'
import { ref } from 'vue'

export interface SosSignalItem {
  id: string
  userId: string
  username: string
  userFullName: string
  avatarUrl?: string | null
  latitude: number
  longitude: number
  problemCode: string
  problemLabel: string
  message: string
  source: string
  rideId?: string | null
  isActive: boolean
  createdAt: string
  resolvedAt?: string | null
}

export const useAppStore = defineStore('app', () => {
  // Enduro (Summer) or Snowmobile (Winter)
  const currentSeason = ref<'enduro' | 'snowmobile'>('enduro')

  const showSosModal = ref(false)
  const activeSosSignals = ref<SosSignalItem[]>([])
  const urgentSosBanner = ref<SosSignalItem | null>(null)

  const toggleSeason = () => {
    currentSeason.value = currentSeason.value === 'enduro' ? 'snowmobile' : 'enduro'
  }

  const upsertSosSignal = (signal: SosSignalItem) => {
    const idx = activeSosSignals.value.findIndex(s => s.id === signal.id)
    if (idx >= 0) {
      activeSosSignals.value[idx] = signal
    } else {
      activeSosSignals.value.unshift(signal)
    }
  }

  const removeSosSignal = (sosId: string) => {
    activeSosSignals.value = activeSosSignals.value.filter(s => s.id !== sosId)
    if (urgentSosBanner.value?.id === sosId) {
      urgentSosBanner.value = null
    }
  }

  return {
    currentSeason,
    toggleSeason,
    showSosModal,
    activeSosSignals,
    urgentSosBanner,
    upsertSosSignal,
    removeSosSignal
  }
})
