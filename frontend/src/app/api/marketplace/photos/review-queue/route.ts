import { accountEndpoint } from '@/modules/identity/services/session-api'

export const GET = accountEndpoint({ method: 'GET', path: '/api/marketplace/photos/review-queue' })
