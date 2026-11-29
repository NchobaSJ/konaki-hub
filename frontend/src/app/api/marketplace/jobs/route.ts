import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', public: true, path: '/api/marketplace/jobs' })
export const POST = accountEndpoint({ method: 'POST', body: true, path: '/api/marketplace/jobs' })
