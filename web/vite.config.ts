import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const connector = 'http://localhost:5100'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5190,
    strictPort: true,
    proxy: {
      '/api': connector,
      '/live': { target: connector, ws: true },
    },
  },
})
