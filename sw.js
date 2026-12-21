const prefix = 'parkmark-shell-'
const cacheName = prefix + (self.parkmark?.version ?? 'dev')
const files = new Set(self.parkmark?.files ?? [])
const devAsset = /^\/(src\/|node_modules\/|@vite\/|@react-refresh$|@id\/)/
const appPage = /^\/(?:$|(?:parking|login|profile|notifications|history|analytics)(?:\/|$))/

self.addEventListener('install', (event) => {
  event.waitUntil(
    (async () => {
      const cache = await caches.open(cacheName)
      await cache.addAll(self.parkmark?.files ?? ['/index.html'])
      await self.skipWaiting()
    })(),
  )
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    (async () => {
      const names = await caches.keys()
      await Promise.all(
        names
          .filter((name) => name.startsWith(prefix) && name !== cacheName)
          .map((name) => caches.delete(name)),
      )
      await self.clients.claim()
    })(),
  )
})

if (!self.parkmark) {
  self.addEventListener('message', (event) => {
    if (event.data?.type !== 'dev-assets') return
    const assets = event.data.urls.filter((url) => {
      const { origin, pathname } = new URL(url)
      return origin === self.location.origin && devAsset.test(pathname)
    })
    event.waitUntil(
      caches.open(cacheName).then((cache) => cache.addAll(['/index.html', ...assets])),
    )
  })
}

async function networkFirst(request, key) {
  try {
    return await fetch(request)
  } catch {
    const cache = await caches.open(cacheName)
    return (await cache.match(key)) ?? Response.error()
  }
}

self.addEventListener('fetch', (event) => {
  const { request } = event
  const { origin, pathname } = new URL(request.url)
  if (origin !== self.location.origin || request.method !== 'GET') return
  if (request.mode === 'navigate' && appPage.test(pathname)) {
    event.respondWith(networkFirst(request, '/index.html'))
  } else if (files.has(pathname)) {
    event.respondWith(
      caches.open(cacheName).then(async (cache) => (await cache.match(pathname)) ?? fetch(request)),
    )
  } else if (!self.parkmark && devAsset.test(pathname)) {
    event.respondWith(networkFirst(request, request.url))
  }
})
