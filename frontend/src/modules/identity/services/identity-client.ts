type Action = 'register' | 'verify-email' | 'resend-verification'

export function submitIdentityForm(action: Action, data: Record<string, string>, returnTo?: string) {
  const query = action === 'register' && returnTo ? `?${new URLSearchParams({ returnTo })}` : ''
  return fetch(`/api/auth/${action}${query}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(data),
  })
}
