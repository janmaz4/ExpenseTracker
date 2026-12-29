import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The page always calls /api on its own address. Locally Vite forwards it to the .NET API;
// on AWS, CloudFront does the same, so CORS is not needed in either case.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/api': process.env.API_URL ?? 'http://localhost:5171' },
  },
})
