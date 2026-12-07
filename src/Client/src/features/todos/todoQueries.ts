import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../lib/api/client'
import { problemMessage } from '../../lib/api/problemDetails'
import i18n from '@/lib/i18n'

// Cache key for the Todo list. Anything that changes Todos invalidates it, which refetches
// the list wherever it's shown.
export const todoKeys = {
  all: ['todos'] as const,
}

export function useTodos() {
  return useQuery({
    queryKey: todoKeys.all,
    // Fetched again whenever the page opens: while it's closed nothing listens for changes, and
    // Todos also change elsewhere (other members, API keys, AI assistants).
    refetchOnMount: 'always',
    queryFn: async () => {
      const { data, response } = await api.GET('/api/todos')
      if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotLoadYourTodos'))
      return data
    },
  })
}

export function useCreateTodo() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (title: string) => {
      const { error, response } = await api.POST('/api/todos', { body: { title } })
      // The API validates with FluentValidation and answers 400 with ProblemDetails.
      if (!response.ok) throw new Error(problemMessage(error, i18n.t('errors.couldNotAddTheTodo')))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  })
}

export function useCompleteTodo() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (id: string) => {
      const { response } = await api.POST('/api/todos/{id}/complete', { params: { path: { id } } })
      if (!response.ok) throw new Error(i18n.t('errors.couldNotCompleteTheTodo'))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  })
}

// Schedules a "remind me" reminder; it arrives later over SignalR (see useTodoRealtime).
export function useRemindTodo() {
  return useMutation({
    mutationFn: async ({ id, minutes }: { id: string; minutes: number }) => {
      const { data, error, response } = await api.POST('/api/todos/{id}/remind', {
        params: { path: { id } },
        body: { minutes },
      })
      if (!response.ok || !data) throw new Error(problemMessage(error, i18n.t('errors.couldNotSetTheReminder')))
      return data
    },
  })
}

// Attaches a file to a Todo. The file goes straight to storage with a signed URL, never through
// the API (see the API's Features/Todos/TodoAttachments.cs):
//   1. ask the API for an upload URL (it checks the Todo has room and the file isn't too large),
//   2. PUT the file to that URL with the headers it came with,
//   3. tell the API it's there, with the upload token from step 1.
export function useAttachFile(todoId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (file: File) => {
      const started = await api.POST('/api/todos/{id}/attachments/uploads', {
        params: { path: { id: todoId } },
        body: { fileName: file.name, contentType: file.type || 'application/octet-stream', size: file.size },
      })
      if (!started.response.ok || !started.data) throw new Error(problemMessage(started.error, i18n.t('errors.couldNotAttachTheFile')))

      // Not through the API client: the URL may be another site (S3, Azure), which mustn't get
      // the access token.
      const upload = await fetch(started.data.uploadUrl, { method: 'PUT', headers: started.data.headers, body: file })
      if (!upload.ok) throw new Error(i18n.t('errors.couldNotUploadTheFileTryAgain'))

      const finished = await api.POST('/api/todos/{id}/attachments', {
        params: { path: { id: todoId } },
        body: { uploadToken: started.data.uploadToken },
      })
      if (!finished.response.ok || !finished.data) throw new Error(problemMessage(finished.error, i18n.t('errors.couldNotAttachTheFile')))
      return finished.data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  })
}

// Downloads an attachment: the API gives a short-lived link, which the browser saves as the
// file (the link says so, Content-Disposition: attachment), without leaving the page.
export async function downloadAttachment(todoId: string, attachmentId: string) {
  const { data, response } = await api.GET('/api/todos/{id}/attachments/{attachmentId}', {
    params: { path: { id: todoId, attachmentId } },
  })
  if (!response.ok || !data) throw new Error(i18n.t('errors.couldNotDownloadTheFileTryAgain2'))
  const link = document.createElement('a')
  link.href = data.url
  link.click()
}

export function useRemoveAttachment(todoId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (attachmentId: string) => {
      const { response } = await api.DELETE('/api/todos/{id}/attachments/{attachmentId}', {
        params: { path: { id: todoId, attachmentId } },
      })
      if (!response.ok) throw new Error(i18n.t('errors.couldNotRemoveTheFile'))
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  })
}
