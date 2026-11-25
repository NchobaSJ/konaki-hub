import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', body: true, clear: true, path: '/api/auth/change-password' })
