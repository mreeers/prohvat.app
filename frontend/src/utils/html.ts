const HTML_ESCAPE_MAP: Record<string, string> = {
  '&': '&amp;',
  '<': '&lt;',
  '>': '&gt;',
  '"': '&quot;',
  "'": '&#39;'
}

export function escapeHtml(value: unknown): string {
  if (value === null || value === undefined) return ''
  return String(value).replace(/[&<>"']/g, (ch) => HTML_ESCAPE_MAP[ch] ?? ch)
}

export function sanitizeUrl(url: string | null | undefined, fallback = ''): string {
  if (!url) return fallback
  const trimmed = url.trim()
  if (!trimmed) return fallback

  const isSafeRelative = trimmed.startsWith('/') && !trimmed.startsWith('//')
  const isSafeAbsolute = /^https?:\/\//i.test(trimmed)
  if (!isSafeRelative && !isSafeAbsolute) return fallback

  // Prevent breaking out of CSS url('...') or HTML attributes
  return trimmed
    .replace(/[\u0000-\u001F\u007F]/g, '')
    .replace(/'/g, '%27')
    .replace(/"/g, '%22')
    .replace(/\(/g, '%28')
    .replace(/\)/g, '%29')
    .replace(/</g, '%3C')
    .replace(/>/g, '%3E')
}
