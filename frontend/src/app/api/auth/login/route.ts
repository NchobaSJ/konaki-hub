import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', public: true, body: true, login: true, path: '/api/auth/login' })
