import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', public: true, body: true, path: '/api/auth/forgot-password' })
