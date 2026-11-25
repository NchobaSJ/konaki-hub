import { cookies } from 'next/headers'
import { redirect } from 'next/navigation'
import type { ReactNode } from 'react'
import { refreshCookie } from '@/modules/identity/services/session-api'
import { WorkspaceShell } from '@/modules/identity/components/workspace-shell'

export default async function WorkspaceLayout({ children }: { children: ReactNode }) {
  if (!(await cookies()).has(refreshCookie)) redirect('/login')
  return <WorkspaceShell>{children}</WorkspaceShell>
}
