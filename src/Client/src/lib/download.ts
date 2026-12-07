import { api } from './api/client'
import type { paths } from './api/schema'
import i18n from '@/lib/i18n'

// The API's downloads. Only those the app's API has: without organisations, the API types that
// `npm run gen:api` generates have no organisation export.
type DownloadPath = Extract<'/api/account/export' | '/api/organisation/export', keyof paths>

// Downloads a file from the API as the signed-in user (the browser can't add the access token to
// a plain link), and saves it under the name the API gives it.
export async function downloadFile(path: DownloadPath, fallbackName: string) {
  const { data, response } = await api.GET(path, { parseAs: 'blob' })
  if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotDownloadTheFileTryAgain'))
  const name = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? fallbackName
  const url = URL.createObjectURL(data)
  const link = document.createElement('a')
  link.href = url
  link.download = name
  link.click()
  URL.revokeObjectURL(url)
}
