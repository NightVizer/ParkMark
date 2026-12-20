import react from '@vitejs/plugin-react'
import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [
    react(),
    {
      name: 'parkmark-offline',
      enforce: 'post',
      apply: 'build',
      generateBundle(_, bundle) {
        const worker = readFileSync(new URL('./sw.js', import.meta.url), 'utf8')
        const files = [
          '/index.html',
          ...Object.keys(bundle)
            .filter((file) => file.startsWith('assets/') && !file.endsWith('.map'))
            .map((file) => '/' + file),
        ]
        const html = bundle['index.html']
        const version = createHash('sha256')
          .update(worker)
          .update(JSON.stringify(files))
          .update(html?.type === 'asset' ? html.source : '')
          .digest('hex')
          .slice(0, 16)
        this.emitFile({
          type: 'asset',
          fileName: 'sw.js',
          source: `self.parkmark = ${JSON.stringify({ files, version })}\n${worker}`,
        })
      },
    },
  ],
  build: {
    rolldownOptions: {
      output: {
        codeSplitting: { groups: [{ name: 'dexie', test: /node_modules[\\/]dexie[\\/]/ }] },
      },
    },
  },
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    proxy: {
      '/api': { target: 'http://localhost:5118', changeOrigin: true },
      '/hubs': { target: 'http://localhost:5118', changeOrigin: true, ws: true },
    },
  },
})
