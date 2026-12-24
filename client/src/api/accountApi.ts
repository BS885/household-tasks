import { api } from './apiClient'

// Asks for the export file and hands it to the browser as a download.
// It is done with axios (and not a plain link) so that a failure, for example an ended session,
// arrives as an ApiError that the screen can handle, instead of a broken file.
export async function downloadExport(): Promise<void> {
  const response = await api.get<Blob>('/api/account/export', { responseType: 'blob' })

  const url = URL.createObjectURL(response.data)
  const link = document.createElement('a')
  link.href = url
  link.download = `household-tasks-export-${new Date().toISOString().slice(0, 10)}.json`
  link.click()
  URL.revokeObjectURL(url) // free the temporary address
}

// Deletes the account and its household. It cannot be undone.
// The password is sent only when the person typed one (an account that signs in with Google has none).
export async function deleteAccount(confirmEmail: string, password: string): Promise<void> {
  await api.post('/api/account/delete', { confirmEmail, password: password || null })
}
