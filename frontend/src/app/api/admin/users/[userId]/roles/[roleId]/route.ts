import { forwardSession } from '@/modules/identity/services/session-api'

const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i

export async function DELETE(request: Request, context: { params: Promise<{ userId: string; roleId: string }> }) {
  const { userId, roleId } = await context.params
  if (!guid.test(userId) || !guid.test(roleId)) return new Response(null, { status: 404 })
  return forwardSession(request, { method: 'DELETE', path: `/api/admin/users/${userId}/roles/${roleId}` })
}
