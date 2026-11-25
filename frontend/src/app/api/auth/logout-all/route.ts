import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', clear: true, path: '/api/auth/logout-all' })
