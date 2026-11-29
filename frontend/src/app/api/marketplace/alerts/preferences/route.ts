import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', path: '/api/marketplace/alerts/preferences' })
export const PUT = accountEndpoint({ method: 'PUT', body: true, path: '/api/marketplace/alerts/preferences' })
