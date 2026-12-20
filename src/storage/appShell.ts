async function registerAppShell() {
  await navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' })
  if (import.meta.env.DEV) {
    const { active } = await navigator.serviceWorker.ready
    const urls = new Set(performance.getEntriesByType('resource').map((entry) => entry.name))
    for (const path of Object.keys(import.meta.glob('/src/UI/**/*.{svg,woff2}'))) {
      urls.add(new URL(path, location.origin).href)
    }
    active?.postMessage({ type: 'dev-assets', urls: [...urls] })
  }
}

if ('serviceWorker' in navigator && window.isSecureContext) {
  window.addEventListener(
    'load',
    () => {
      void registerAppShell().catch(() => undefined)
    },
    { once: true },
  )
}
