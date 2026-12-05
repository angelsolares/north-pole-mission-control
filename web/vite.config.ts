import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API (NorthPole.Api) serves the built app from its wwwroot folder in production.
// In development Vite proxies API, real-time and docs calls to it.
const api = 'http://localhost:5210'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    proxy: {
      '/api': api,
      '/hubs': { target: api, ws: true },
      '/docs': api,
      '/openapi': api,
      '/health': api,
    },
  },
  build: {
    outDir: '../src/NorthPole.Api/wwwroot',
    emptyOutDir: true,
  },
})
