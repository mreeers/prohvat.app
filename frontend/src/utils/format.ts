/**
 * Единый словарь сложности покатушек.
 * Бэкенд и старые экраны используют и строки (Easy/Middle/Hard/Light), и числа 1–5.
 */
export type ComplexityKey = 'light' | 'middle' | 'hard'

const COMPLEXITY_LABELS: Record<string, string> = {
  easy: 'Лёгкая',
  light: 'Лёгкая',
  '1': 'Лёгкая',
  middle: 'Средняя',
  medium: 'Средняя',
  '2': 'Средняя',
  hard: 'Сложная',
  '3': 'Сложная',
  expert: 'Очень сложная',
  '4': 'Очень сложная',
  extreme: 'Экстремальная',
  '5': 'Экстремальная'
}

export function complexityKey(value: unknown): ComplexityKey {
  const key = String(value ?? '').trim().toLowerCase()
  if (key === 'hard' || key === '3' || key === 'expert' || key === '4' || key === 'extreme' || key === '5') {
    return key === '3' || key === 'hard' ? 'hard' : 'hard'
  }
  if (key === 'middle' || key === 'medium' || key === '2') return 'middle'
  return 'light'
}

export function complexityLabel(value: unknown, fallback = 'Не указана'): string {
  const key = String(value ?? '').trim().toLowerCase()
  return COMPLEXITY_LABELS[key] || fallback
}

export function complexityColor(value: unknown): string {
  const key = String(value ?? '').trim().toLowerCase()
  if (key === '1' || key === 'easy' || key === 'light') return '#4caf50'
  if (key === '2' || key === 'middle' || key === 'medium') return '#ff9800'
  if (key === '3' || key === 'hard') return '#ff5252'
  if (key === '4' || key === 'expert') return 'var(--accent-primary)'
  if (key === '5' || key === 'extreme') return '#f44336'
  return '#ff9800'
}

/** Нормализует сложность из формы/редактирования в число 1–3 для API. */
export function complexityToNumber(value: unknown): number {
  const key = String(value ?? '').trim().toLowerCase()
  if (['2', 'middle', 'medium'].includes(key)) return 2
  if (['3', '4', '5', 'hard', 'expert', 'extreme'].includes(key)) return 3
  return 1
}

export function formatDateTimeRu(dateStr: string | null | undefined): string {
  if (!dateStr) return 'Дата не указана'
  const date = new Date(dateStr)
  if (Number.isNaN(date.getTime())) return 'Дата не указана'
  return date.toLocaleString('ru-RU', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
    hour: '2-digit',
    minute: '2-digit'
  })
}

export function formatDateRu(dateStr: string | null | undefined): string {
  if (!dateStr) return 'Дата не указана'
  const date = new Date(dateStr)
  if (Number.isNaN(date.getTime())) return 'Дата не указана'
  return date.toLocaleDateString('ru-RU', {
    day: 'numeric',
    month: 'long',
    year: 'numeric'
  })
}
