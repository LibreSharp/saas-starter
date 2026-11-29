import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'

// The fake API for unit tests. Each test adds the responses it needs with server.use(...), for
// example: server.use(http.get('*/api/todos', () => HttpResponse.json([]))). Every page asks for
// the cookie settings (features/consent), so that answer is always there: analytics off, as in a
// new app. A test can replace it with server.use too.
export const server = setupServer(
  http.get('*/api/consent/options', () => HttpResponse.json({ googleTagManagerId: null, version: 1 })),
)
