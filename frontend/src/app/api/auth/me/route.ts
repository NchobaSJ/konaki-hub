import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', path: '/api/auth/me' })
export const PATCH = accountEndpoint({ method: 'PATCH', body: true, path: '/api/auth/me' })
