import axios from 'axios'
import { getApiBaseUrl } from '../config/env'

// На вебе использует относительный '/api' (vite proxy / nginx).
// В нативном приложении Capacitor подставляет адрес сервера из настроек/env.
const api = axios.create({
  baseURL: getApiBaseUrl()
})

api.interceptors.request.use((config) => {
  config.baseURL = getApiBaseUrl()
  return config
})

export default api
