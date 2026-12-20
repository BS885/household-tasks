import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    // בפיתוח: בקשות ל-API עוברות לשרת ה-.NET
    proxy: {
      '/health': 'http://localhost:5000',
    },
  },
})
