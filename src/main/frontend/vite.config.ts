import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  build: {
    outDir: '../resources/static',
    emptyOutDir: true,
  },
  server: {
    proxy: {
      // Port backendu z env BACKEND_PORT (domyślnie 8080 = Java; 8081 = .NET).
      // Umożliwia przełączanie frontendu między backendami bez zmian w kodzie.
      '/api': {
        target: `http://localhost:${process.env.BACKEND_PORT ?? '8080'}`,
        changeOrigin: true,
      },
    },
  },
})
