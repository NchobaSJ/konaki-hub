import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', path: '/api/admin/security-events' })
