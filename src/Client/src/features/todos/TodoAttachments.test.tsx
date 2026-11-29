import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { server } from '../../test/server'
import { renderPage } from '../../test/render'
import { TodoList } from './TodoList'
import { formatSize } from '@/lib/formatSize'

vi.mock('./useTodoRealtime', () => ({ useTodoRealtime: () => ({ reminders: [], dismiss: vi.fn() }) }))

type Attachment = { id: string; fileName: string; contentType: string; size: number; key: string; addedAt: string }
type Todo = { id: string; title: string; isComplete: boolean; attachments: Attachment[] }

const quote: Attachment = {
  id: 'a1',
  fileName: 'Quote.pdf',
  contentType: 'application/pdf',
  size: 2048,
  key: 'users/u1/todos/1/a1.pdf',
  addedAt: '2026-11-29T10:00:00Z',
}

describe('Todo attachments', () => {
  let todos: Todo[]

  beforeEach(() => {
    todos = [{ id: '1', title: 'Send the quote', isComplete: false, attachments: [] }]
    server.use(http.get('*/api/todos', () => HttpResponse.json(todos)))
  })

  afterEach(() => vi.restoreAllMocks())

  it('uploads a chosen file to the signed URL, then attaches it', async () => {
    const steps: unknown[] = []
    server.use(
      http.post('*/api/todos/1/attachments/uploads', async ({ request }) => {
        steps.push({ start: await request.json() })
        return HttpResponse.json({
          uploadUrl: 'https://files.example.com/upload?signature=abc',
          headers: { 'Content-Type': 'application/pdf' },
          expiresAt: '2030-01-01T00:00:00Z',
          uploadToken: 'token-1',
        })
      }),
      http.put('https://files.example.com/upload', async ({ request }) => {
        steps.push({
          put: await request.text(),
          contentType: request.headers.get('Content-Type'),
          // The storage is another site: it must never see the access token.
          authorization: request.headers.get('Authorization'),
        })
        return new HttpResponse(null, { status: 200 })
      }),
      http.post('*/api/todos/1/attachments', async ({ request }) => {
        steps.push({ finish: await request.json() })
        todos = [{ ...todos[0], attachments: [quote] }]
        return HttpResponse.json(quote)
      }),
    )
    renderPage(<TodoList />, '/todos')
    await screen.findByText('Send the quote')

    const file = new File(['%PDF-1.7'], 'Quote.pdf', { type: 'application/pdf' })
    await userEvent.upload(fileInput(), file)

    const list = await screen.findByRole('list', { name: 'Attachments' })
    expect(within(list).getByRole('button', { name: 'Quote.pdf' })).toBeInTheDocument()
    expect(within(list).getByText('2 KB')).toBeInTheDocument()
    expect(steps).toEqual([
      { start: { fileName: 'Quote.pdf', contentType: 'application/pdf', size: 8 } },
      { put: '%PDF-1.7', contentType: 'application/pdf', authorization: null },
      { finish: { uploadToken: 'token-1' } },
    ])
  })

  it("shows why the API won't take the file", async () => {
    server.use(
      http.post('*/api/todos/1/attachments/uploads', () =>
        HttpResponse.json({ title: 'One or more validation errors occurred.', errors: { File: ['The file can be at most 25 MB.'] } }, { status: 400 }),
      ),
    )
    renderPage(<TodoList />, '/todos')
    await screen.findByText('Send the quote')

    await userEvent.upload(fileInput(), new File(['x'], 'huge.mov'))

    expect(await screen.findByRole('alert')).toHaveTextContent('The file can be at most 25 MB.')
  })

  it('downloads an attachment from the link the API gives', async () => {
    todos = [{ ...todos[0], attachments: [quote] }]
    server.use(
      http.get('*/api/todos/1/attachments/a1', () => HttpResponse.json({ url: 'https://files.example.com/a1.pdf?signature=xyz' })),
    )
    const clicked: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push(this.href)
    })
    renderPage(<TodoList />, '/todos')

    await userEvent.click(await screen.findByRole('button', { name: 'Quote.pdf' }))

    await waitFor(() => expect(clicked).toEqual(['https://files.example.com/a1.pdf?signature=xyz']))
  })

  it('removes an attachment', async () => {
    todos = [{ ...todos[0], attachments: [quote] }]
    server.use(
      http.delete('*/api/todos/1/attachments/a1', () => {
        todos = [{ ...todos[0], attachments: [] }]
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderPage(<TodoList />, '/todos')

    await userEvent.click(await screen.findByRole('button', { name: 'Remove Quote.pdf' }))

    await waitFor(() => expect(screen.queryByRole('list', { name: 'Attachments' })).not.toBeInTheDocument())
  })
})

// The file input behind the "Attach file" button (the button opens it).
function fileInput(): HTMLInputElement {
  expect(screen.getByRole('button', { name: 'Attach a file to Send the quote' })).toBeInTheDocument()
  return document.querySelector('input[type="file"]')!
}

describe('formatSize', () => {
  it('uses bytes, KB or MB', () => {
    expect(formatSize(512)).toBe('512 B')
    expect(formatSize(2048)).toBe('2 KB')
    expect(formatSize(25 * 1024 * 1024)).toBe('25.0 MB')
  })
})
