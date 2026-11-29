import { accountEndpoint } from '@/modules/identity/services/session-api'

export const POST = accountEndpoint({ method: 'POST', body: true, path: '/api/marketplace/service-requests' })
