/// <reference types="vitest/config" />
import { defineConfig } from 'vite'
import { reactRouter } from '@react-router/dev/vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { fileURLToPath } from 'node:url'

// The API's address: from Aspire when it starts the dev server (--aspire), else the default.
const apiUrl = process.env.services__api__http__0 ?? 'http://localhost:5133'

// https://vite.dev/config/
export default defineConfig({
  // React Router's plugin builds the app (react-router.config.ts); the unit tests render
  // components on their own, with the plain React plugin.
  plugins: [tailwindcss(), process.env.VITEST ? react() : reactRouter()],
  // "@/..." imports from src, as in tsconfig.app.json.
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    proxy: {
      '/api': {
        target: apiUrl,
        changeOrigin: true,
        // Also proxy the SignalR WebSocket (/api/hub) used for live updates.
        ws: true,
      },
      // Uploaded profile pictures and organisation logos, which the API serves.
      '/media': { target: apiUrl, changeOrigin: true },
    },
  },
  // Unit tests (npm test): Vitest in a simulated browser (jsdom), with the API faked by MSW.
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
  },
})
