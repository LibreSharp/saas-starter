import i18n from '@/lib/i18n'

// Profile pictures and organisation logos are cropped and resized here, in the browser, before
// they're uploaded, so the server needs no image library: it only checks that what arrives is a
// small PNG, JPEG or WebP picture (Pictures/ImageFiles.cs).

export const pictureSize = 256

// Crops the middle square of an image file and scales it to pictureSize × pictureSize, as WebP
// where the browser can write it (PNG otherwise, which keeps transparency for logos).
export async function preparePicture(file: File): Promise<Blob> {
  let bitmap: ImageBitmap
  try {
    bitmap = await createImageBitmap(file)
  } catch {
    throw new Error(i18n.t('errors.thatFileIsntAPictureThisBrowser'))
  }

  const side = Math.min(bitmap.width, bitmap.height)
  const canvas = document.createElement('canvas')
  canvas.width = pictureSize
  canvas.height = pictureSize
  const context = canvas.getContext('2d')
  if (!context) throw new Error(i18n.t('errors.thisBrowserCantResizePictures'))
  context.imageSmoothingQuality = 'high'
  context.drawImage(bitmap, (bitmap.width - side) / 2, (bitmap.height - side) / 2, side, side, 0, 0, pictureSize, pictureSize)
  bitmap.close()

  const webp = await toBlob(canvas, 'image/webp', 0.9)
  // Browsers that can't write WebP return PNG instead.
  return webp?.type === 'image/webp' ? webp : ((await toBlob(canvas, 'image/png')) ?? fail())
}

function toBlob(canvas: HTMLCanvasElement, type: string, quality?: number): Promise<Blob | null> {
  return new Promise((resolve) => canvas.toBlob(resolve, type, quality))
}

function fail(): never {
  throw new Error(i18n.t('errors.thisBrowserCantResizePictures'))
}

// The address of someone's Gravatar (https://gravatar.com): the SHA-256 hash of their trimmed,
// lower-case email. d=404 makes Gravatar answer 404 when they have none, so the initials show.
export async function gravatarUrl(email: string): Promise<string> {
  const bytes = new TextEncoder().encode(email.trim().toLowerCase())
  const hash = new Uint8Array(await crypto.subtle.digest('SHA-256', bytes))
  const hex = Array.from(hash, (b) => b.toString(16).padStart(2, '0')).join('')
  return `https://gravatar.com/avatar/${hex}?s=${pictureSize}&d=404`
}

// Up to two letters for a name or email: "Ada Lovelace" → "AL", "ada@example.com" → "A".
export function initials(name: string): string {
  const words = name.split('@')[0].split(/[\s._-]+/).filter(Boolean)
  return words
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('')
}
