import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'

// The fake API for unit tests. Each test adds the responses it needs with server.use(...), for
// example: server.use(http.get('*/api/todos', () => HttpResponse.json([]))). Every page asks for
// the cookie settings (features/consent) and the terms (features/legal), so those answers are
// always there: analytics off and no terms, as in a new app. A test can replace them with
// server.use too.
export const server = setupServer(
  http.get('*/api/consent/options', () => HttpResponse.json({ googleTagManagerId: null, version: 1 })),
  http.get('*/api/legal/options', () => HttpResponse.json({ termsUrl: null, privacyUrl: null, version: 1 })),
)
