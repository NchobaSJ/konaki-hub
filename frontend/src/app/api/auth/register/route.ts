import { forwardIdentityRequest } from '@/modules/identity/services/identity-api'
import { preserveRegistrationReturn } from '@/modules/identity/services/session-api'

export async function POST(request: Request) {
  return preserveRegistrationReturn(request, await forwardIdentityRequest(request, 'register'))
}
