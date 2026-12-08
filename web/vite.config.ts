import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],

  server: {
    port: 5173,
    // In development the screen calls /api/... on its own origin and Vite
    // forwards those calls to the .NET API, so no CORS setup is needed.
    proxy: {
      '/api': 'http://localhost:5080',
    },
  },

  build: {
    // Clinic PCs may run browsers several years old: compile modern syntax down.
    target: 'es2019',
  },

  test: {
    environment: 'jsdom',            // a fake browser DOM for component tests
    setupFiles: ['./src/test/setup.ts'],
  },
})
