import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API runs on http://localhost:5072 during development; /api is proxied so the
// browser stays same-origin (cookie auth with SameSite=Strict).
export default defineConfig({
  plugins: [react()],
  build: {
    // The shared vendor bundle (React + Mantine) is ~800 kB minified / ~250 kB gzipped and cached;
    // screens are split per route. Raise the limit so the build does not warn about it.
    chunkSizeWarningLimit: 1000,
  },
  server: {
    proxy: {
      '/api': 'http://localhost:5072',
    },
  },
})
