import { forwardIdentityRequest } from '@/modules/identity/services/identity-api'

export function POST(request: Request) {
  return forwardIdentityRequest(request, 'resend-verification')
}
