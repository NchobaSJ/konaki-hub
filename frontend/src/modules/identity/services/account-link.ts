const uuid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
const tokenFormat = /^[A-Za-z0-9_-]{1,4096}$/

export function captureAccountLink() {
  const url = new URL(window.location.href)
  const userId = url.searchParams.get('userId')
  const token = url.searchParams.get('token')
  if (url.searchParams.has('userId') || url.searchParams.has('token')) {
    url.searchParams.delete('userId')
    url.searchParams.delete('token')
    window.history.replaceState(window.history.state, '', url)
  }
  return userId && uuid.test(userId) && token && tokenFormat.test(token) ? { userId, token } : null
}
