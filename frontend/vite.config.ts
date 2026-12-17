/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  // Em desenvolvimento, pedidos para /api vão para o servidor em C#.
  server: { proxy: { '/api': 'http://localhost:5280' } },
  // Na publicação, as telas prontas vão para a pasta que o C# entrega.
  build: { outDir: '../backend/Biblioteca.Api/wwwroot', emptyOutDir: true, assetsInlineLimit: 0 },
  test: { environment: 'jsdom', globals: true, setupFiles: 'src/setupTests.ts' },
})
