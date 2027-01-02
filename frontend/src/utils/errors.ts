/**
 * Превращает технические ошибки API/сети в понятные пользователю русские сообщения.
 * Сырой текст ошибки остаётся в консоли, а в интерфейс попадает только человеческий текст.
 */
export function friendlyApiError(err: any, fallback = 'Не удалось выполнить действие'): string {
  if (!err) return fallback
  const response = err.response
  if (!response) {
    if (err.code === 'ECONNABORTED') return 'Сервер отвечает слишком долго. Попробуйте ещё раз.'
    return 'Нет соединения с сервером. Проверьте интернет и попробуйте ещё раз.'
  }
  const status = Number(response.status)
  if (status === 401) return 'Сессия истекла. Войдите в аккаунт ещё раз.'
  if (status === 403) return 'Недостаточно прав для этого действия.'
  if (status === 404) return 'Не найдено. Возможно, запись уже удалена.'
  if (status === 409) {
    const detail = extractRussianDetail(response.data)
    return detail || 'Это действие уже было выполнено.'
  }
  if (status === 429) return 'Слишком много попыток. Подождите немного и повторите.'
  if (status >= 500) return 'Сервер временно недоступен. Попробуйте чуть позже.'
  return extractRussianDetail(response.data) || fallback
}

function extractRussianDetail(data: any): string {
  if (!data) return ''
  const raw = data.Error || data.error || data.detail || data.message
  if (typeof raw !== 'string') return ''
  const text = raw.trim()
  if (!text || !/[а-яё]/i.test(text)) return ''
  return text
}
