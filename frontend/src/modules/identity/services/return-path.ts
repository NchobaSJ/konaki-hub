export function safeReturnPath(value: string | null | undefined, fallback = '/dashboard') {
  if (!value || !value.startsWith('/') || value.startsWith('//') || /[\\\u0000-\u001f]/.test(value)) return fallback
  try {
    const origin = 'https://konaki.invalid'
    const url = new URL(value, origin)
    if (url.origin !== origin || /%2f|%5c/i.test(url.pathname) || url.pathname.startsWith('/api/')) return fallback
    return url.pathname + url.search + url.hash
  } catch {
    return fallback
  }
}
