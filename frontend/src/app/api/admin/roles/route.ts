import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', path: '/api/admin/roles' })
export const POST = accountEndpoint({ method: 'POST', body: true, path: '/api/admin/roles' })
