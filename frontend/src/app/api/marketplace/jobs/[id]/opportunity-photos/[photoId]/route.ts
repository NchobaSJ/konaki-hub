import { accountEndpoint } from '@/modules/identity/services/session-api'

export async function GET(request: Request, context: { params: Promise<{ id: string; photoId: string }> }) {
  const { id, photoId } = await context.params
  const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
  if (!guid.test(id) || !guid.test(photoId)) return new Response(null, { status: 404 })
  return accountEndpoint({ method: 'GET', path: `/api/marketplace/jobs/${id}/opportunity-photos/${photoId}` })(request)
}
