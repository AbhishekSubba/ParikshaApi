import { fileURLToPath, URL } from 'node:url';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    // The API only accepts calls from http://localhost:5173 (its CORS list). Stop with an error when the port is taken,
    // instead of quietly moving to 5174, where every call to the API would be refused.
    strictPort: true,
  },
});
