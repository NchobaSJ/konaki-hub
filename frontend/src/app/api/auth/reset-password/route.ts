import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', public: true, body: true, clear: true, path: '/api/auth/reset-password' })
