import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', path: '/api/marketplace/notifications/read-all' })
