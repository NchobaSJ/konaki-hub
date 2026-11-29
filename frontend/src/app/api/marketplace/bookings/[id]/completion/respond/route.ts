import { accountResource } from '@/modules/identity/services/session-api'

export const POST = accountResource('id', { method: 'POST', body: true }, id => `/api/marketplace/bookings/${id}/completion/respond`)
