import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: Number(process.env.PORT) || 5173,   // Aspire передаёт порт через PORT
    strictPort: true,                          // порт нельзя менять: на него настроен Keycloak
  },
})