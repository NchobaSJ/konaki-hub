'use client'

let refreshInProgress: Promise<number> | undefined

function rotate() {
  if (refreshInProgress) return refreshInProgress
  const work = async () => {
    const check = await fetch('/api/auth/me', { cache: 'no-store' })
    if (check.status !== 401) return check.status
    const response = await accountRequest('/api/auth/refresh', 'POST')
    return response.status
  }
  const coordinated = async () => await (navigator.locks ? navigator.locks.request('konaki-session-rotation', work) : work())
  refreshInProgress = coordinated()
    .finally(() => { refreshInProgress = undefined })
  return refreshInProgress
}

export function accountRequest(path: string, method = 'GET', data?: unknown) {
  return fetch(path, {
    method, cache: 'no-store',
    headers: { 'X-Konaki-Action': '1', ...(data === undefined ? {} : { 'Content-Type': 'application/json' }) },
    body: data === undefined ? undefined : JSON.stringify(data),
  })
}

export async function sessionRequest(path: string, method = 'GET', data?: unknown) {
  const original = await accountRequest(path, method, data)
  if (original.status !== 401) return original
  const refreshed = await rotate()
  if (refreshed === 200 || refreshed === 204) return accountRequest(path, method, data)
  if (refreshed === 401) return original
  return Response.json({ message: 'The account service is temporarily unavailable.' }, { status: refreshed })
}
