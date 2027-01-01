const SKIP_SIZE_BYTES = 300 * 1024

function loadImageElement(file: File): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const url = URL.createObjectURL(file)
    const img = new Image()
    img.onload = () => {
      URL.revokeObjectURL(url)
      resolve(img)
    }
    img.onerror = () => {
      URL.revokeObjectURL(url)
      reject(new Error('Не удалось прочитать изображение'))
    }
    img.src = url
  })
}

function canvasToBlob(canvas: HTMLCanvasElement, type: string, quality: number): Promise<Blob | null> {
  return new Promise((resolve) => canvas.toBlob(resolve, type, quality))
}

/**
 * Клиентское сжатие фото перед загрузкой (для слабого мобильного интернета).
 * Не-изображения и мелкие файлы (< 300 КБ) возвращаются без изменений.
 * Пытается сохранить в WebP, при отсутствии поддержки — в JPEG.
 */
export async function compressImageFile(
  file: File,
  maxDimension = 1600,
  quality = 0.82
): Promise<File> {
  if (!file || !file.type.startsWith('image/') || file.size < SKIP_SIZE_BYTES) {
    return file
  }

  try {
    const img = await loadImageElement(file)
    const sourceWidth = img.naturalWidth || img.width
    const sourceHeight = img.naturalHeight || img.height
    if (!sourceWidth || !sourceHeight) return file

    const scale = Math.min(1, maxDimension / Math.max(sourceWidth, sourceHeight))
    const targetWidth = Math.max(1, Math.round(sourceWidth * scale))
    const targetHeight = Math.max(1, Math.round(sourceHeight * scale))

    const canvas = document.createElement('canvas')
    canvas.width = targetWidth
    canvas.height = targetHeight
    const ctx = canvas.getContext('2d')
    if (!ctx) return file

    ctx.drawImage(img, 0, 0, targetWidth, targetHeight)

    let blob = await canvasToBlob(canvas, 'image/webp', quality)
    if (!blob || blob.type !== 'image/webp') {
      blob = await canvasToBlob(canvas, 'image/jpeg', quality)
    }
    if (!blob) return file

    const isWebp = blob.type === 'image/webp'
    const extension = isWebp ? 'webp' : 'jpg'
    const baseName = (file.name || 'image').replace(/\.[^.]+$/, '') || 'image'
    const compressed = new File([blob], `${baseName}.${extension}`, {
      type: blob.type || (isWebp ? 'image/webp' : 'image/jpeg'),
      lastModified: Date.now()
    })

    return compressed.size < file.size ? compressed : file
  } catch {
    return file
  }
}
