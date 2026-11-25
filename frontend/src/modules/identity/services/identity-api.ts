import 'server-only'

type Action = 'register' | 'verify-email' | 'resend-verification'

export async function forwardIdentityRequest(request: Request, action: Action) {
  const headers = { 'Cache-Control': 'no-store' }
  const origin = request.headers.get('origin')
  const host = request.headers.get('host')
  const scheme = request.headers.get('x-forwarded-proto') === 'https' ? 'https' : 'http'
  if (origin && (!host || origin !== `${scheme}://${host}`)) {
    return Response.json({ message: 'Invalid request origin.' }, { status: 403, headers })
  }

  if (request.headers.get('content-type')?.split(';')[0].trim() !== 'application/json') {
    return Response.json({ message: 'A JSON request is required.' }, { status: 415, headers })
  }

  const reader = request.body?.getReader()
  const decoder = new TextDecoder()
  let bytes = 0
  let body = ''
  if (reader) {
    while (true) {
      const { done, value } = await reader.read()
      if (done) break
      bytes += value.byteLength
      if (bytes > 8192) {
        await reader.cancel()
        return Response.json({ message: 'The request is too large.' }, { status: 413, headers })
      }
      body += decoder.decode(value, { stream: true })
    }
    body += decoder.decode()
  }

  try {
    const baseUrl = process.env.API_INTERNAL_URL
    if (!baseUrl) throw new Error('API address is missing')
    const response = await fetch(new URL(`/api/auth/${action}`, baseUrl), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body,
      cache: 'no-store',
      signal: AbortSignal.timeout(20000),
    })

    if (response.status >= 500) throw new Error('Identity service unavailable')

    return new Response(response.body, {
      status: response.status,
      headers: {
        ...headers,
        'Content-Type': response.headers.get('content-type') ?? 'application/json',
      },
    })
  } catch {
    return Response.json({ message: 'The account service is temporarily unavailable.' }, { status: 503, headers })
  }
}
