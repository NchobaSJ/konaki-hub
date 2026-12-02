import 'server-only'

import { createHash, randomUUID } from 'node:crypto'
import { cookies } from 'next/headers'
import { NextResponse } from 'next/server'
import { safeReturnPath } from './return-path'

const secure = process.env.NODE_ENV === 'production' && process.env.KONAKI_LOCAL_HTTP !== 'true'
const prefix = secure ? '__Host-' : ''
export const accessCookie = `${prefix}konaki-access`
export const registrationReturnCookie = `${prefix}konaki-register-return`
export const refreshCookie = `${prefix}konaki-refresh`
const cookieOptions = { httpOnly: true, secure, sameSite: 'lax' as const, path: '/' }
const noStore = { 'Cache-Control': 'no-store' }
const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i

type Method = 'GET' | 'POST' | 'PATCH' | 'DELETE' | 'PUT'
type Endpoint = { method: Method; path: string; public?: boolean; body?: boolean; login?: boolean; clear?: boolean; viewer?: boolean; multipart?: boolean }
type Tokens = { accessToken: string; refreshToken: string; expiresIn: number; refreshExpiresIn: number }
const refreshes = new Map<string, Promise<Tokens | number>>()

function failure(status: number, message: string) {
  return NextResponse.json({ message }, { status, headers: noStore })
}

function writeTokens(response: NextResponse, tokens: Tokens) {
  response.cookies.set(accessCookie, tokens.accessToken, { ...cookieOptions, maxAge: tokens.expiresIn })
  response.cookies.set(refreshCookie, tokens.refreshToken, { ...cookieOptions, maxAge: tokens.refreshExpiresIn })
  return response
}

function clearTokens(response: NextResponse) {
  for (const name of [accessCookie, refreshCookie]) response.cookies.set(name, '', { ...cookieOptions, maxAge: 0 })
  return response
}

function upstream(path: string, init: RequestInit) {
  const base = process.env.API_INTERNAL_URL
  if (!base) throw new Error('API is not configured')
  return fetch(new URL(path, base), { ...init, cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(25000) })
}

function trustedMutation(request: Request) {
  const host = request.headers.get('host')
  const scheme = secure ? 'https' : request.headers.get('x-forwarded-proto') === 'https' ? 'https' : 'http'
  return host && request.headers.get('origin') === `${scheme}://${host}`
    && request.headers.get('x-konaki-action') === '1'
}

async function readBody(request: Request) {
  if (request.headers.get('content-type')?.split(';')[0].trim() !== 'application/json')
    return failure(415, 'A JSON request is required.')
  const reader = request.body?.getReader()
  if (!reader) return failure(400, 'A request body is required.')
  const decoder = new TextDecoder()
  let bytes = 0
  let body = ''
  while (true) {
    const { done, value } = await reader.read()
    if (done) return body + decoder.decode()
    bytes += value.byteLength
    if (bytes > 8192) {
      await reader.cancel()
      return failure(413, 'The request is too large.')
    }
    body += decoder.decode(value, { stream: true })
  }
}

async function readMultipart(request: Request) {
  const limit = 10 * 1024 * 1024 + 64 * 1024
  if (!request.headers.get('content-type')?.toLowerCase().startsWith('multipart/form-data;'))
    return failure(415, 'Upload an image as multipart form data.')
  if (Number(request.headers.get('content-length')) > limit)
    return failure(413, 'The image is too large.')
  const reader = request.body?.getReader()
  if (!reader) return failure(400, 'An image is required.')
  const chunks: Uint8Array[] = []
  let length = 0
  while (true) {
    const { done, value } = await reader.read()
    if (done) break
    length += value.byteLength
    if (length > limit) {
      await reader.cancel()
      return failure(413, 'The image is too large.')
    }
    chunks.push(value)
  }
  const data = new Uint8Array(length)
  let offset = 0
  for (const chunk of chunks) {
    data.set(chunk, offset)
    offset += chunk.byteLength
  }
  return data.buffer
}

function rotation(token: string) {
  const key = createHash('sha256').update(token).digest('hex')
  const active = refreshes.get(key)
  if (active) return active
  const task = (async () => {
    const response = await upstream('/api/auth/refresh', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ refreshToken: token }),
    })
    return response.ok ? await response.json() as Tokens : response.status
  })().finally(() => refreshes.delete(key))
  refreshes.set(key, task)
  return task
}

export function preserveRegistrationReturn(request: Request, response: Response) {
  const destination = safeReturnPath(new URL(request.url).searchParams.get('returnTo'), '')
  if (!response.ok || !destination) return response
  const result = new NextResponse(response.body, { status: response.status, headers: response.headers })
  result.cookies.set(registrationReturnCookie, destination, { ...cookieOptions, maxAge: 30 * 60 })
  return result
}

export async function refreshSession(request: Request) {
  if (!trustedMutation(request)) return failure(403, 'Invalid request origin.')
  const token = (await cookies()).get(refreshCookie)?.value
  if (!token) return clearTokens(failure(401, 'Sign in again to continue.'))
  try {
    const result = await rotation(token)
    if (typeof result === 'number') {
      if (result === 401 || result === 400) return clearTokens(failure(401, 'Sign in again to continue.'))
      return failure(result === 429 ? 429 : 503, 'The account service is temporarily unavailable.')
    }
    return writeTokens(new NextResponse(null, { status: 204, headers: noStore }), result)
  } catch {
    return failure(503, 'The account service is temporarily unavailable.')
  }
}

export async function forwardSession(request: Request, endpoint: Endpoint) {
  if (endpoint.method !== 'GET' && !trustedMutation(request)) return failure(403, 'Invalid request origin.')
  const access = (await cookies()).get(accessCookie)?.value
  if (!endpoint.public && !access) return failure(401, 'Sign in again to continue.')
  try {
    const visitorName = `${prefix}konaki-market-viewer`
    const existingVisitor = endpoint.viewer ? (await cookies()).get(visitorName)?.value : undefined
    const visitor = endpoint.viewer ? existingVisitor && guid.test(existingVisitor) ? existingVisitor : randomUUID() : undefined
    const body = visitor ? JSON.stringify({ visitor }) : endpoint.multipart ? await readMultipart(request)
      : endpoint.body ? await readBody(request) : undefined
    if (body instanceof NextResponse) return body
    const headers = new Headers()
    if ((!endpoint.public || endpoint.viewer) && access) headers.set('Authorization', `Bearer ${access}`)
    if (body) headers.set('Content-Type', endpoint.multipart ? request.headers.get('content-type')! : 'application/json')
    if (endpoint.login) headers.set('User-Agent', (request.headers.get('user-agent') ?? '').slice(0, 512))
    const query = new URL(request.url).search
    const response = await upstream(endpoint.path + query, { method: endpoint.method, headers, body })
    if (response.status >= 500) return failure(503, 'The account service is temporarily unavailable.')
    if (endpoint.login && response.ok) {
      const tokens: Tokens = await response.json()
      const signedIn = writeTokens(new NextResponse(null, { status: 204, headers: noStore }), tokens)
      signedIn.cookies.set(registrationReturnCookie, '', { ...cookieOptions, maxAge: 0 })
      return signedIn
    }
    const forwarded = new NextResponse(response.body, {
      status: response.status, headers: { ...noStore, 'Content-Type': response.headers.get('content-type') ?? 'application/json', 'X-Content-Type-Options': 'nosniff' },
    })
    if (visitor && visitor !== existingVisitor && response.ok) {
      forwarded.cookies.set(visitorName, visitor, { ...cookieOptions, maxAge: 30 * 24 * 60 * 60 })
    }
    return endpoint.clear && response.ok ? clearTokens(forwarded) : forwarded
  } catch {
    return failure(503, 'The account service is temporarily unavailable.')
  }
}

export function accountEndpoint(endpoint: Endpoint) {
  return (request: Request) => forwardSession(request, endpoint)
}

export function accountResource<K extends string>(
  key: K, endpoint: Omit<Endpoint, 'path'>, path: (id: string) => string,
) {
  return async (request: Request, context: { params: Promise<Record<K, string>> }) => {
    const id = (await context.params)[key]
    return guid.test(id) ? forwardSession(request, { ...endpoint, path: path(id) }) : failure(404, 'Resource unavailable.')
  }
}
