'use client'

import { useId, useState } from 'react'
import { input } from './account-form-styles'

export function PasswordField({ name, label, current = false, onValue }: {
  name: string; label: string; current?: boolean; onValue?: (value: string) => void
}) {
  const id = useId()
  const [visible, setVisible] = useState(false)
  return (
    <div>
      <label htmlFor={id} className="block text-sm font-medium text-slate-900">{label}</label>
      <div className="relative">
        <input id={id} name={name} type={visible ? 'text' : 'password'} required
          maxLength={128} minLength={current ? undefined : 12}
          autoComplete={current ? 'current-password' : 'new-password'}
          className={`min-h-12 pr-16 ${input}`} onChange={event => onValue?.(event.target.value)} />
        <button type="button" className="absolute right-1 top-0 min-h-12 rounded-md px-2 text-sm font-semibold text-[#163e35] focus-visible:outline-2"
          onClick={() => setVisible(!visible)} aria-label={`${visible ? 'Hide' : 'Show'} ${label.toLowerCase()}`}>
          {visible ? 'Hide' : 'Show'}
        </button>
      </div>
    </div>
  )
}

export function PasswordRequirements({ value }: { value: string }) {
  const requirements: [string, boolean][] = [
    ['12 characters', value.length >= 12],
    ['uppercase letter', /[A-Z]/.test(value)],
    ['lowercase letter', /[a-z]/.test(value)],
    ['number', /[0-9]/.test(value)],
    ['symbol', /[^a-zA-Z0-9]/.test(value)],
  ]
  return <ul aria-label="Password requirements" className="flex flex-wrap gap-x-3 gap-y-1 text-xs text-slate-700">
    {requirements.map(([description, met]) =>
      <li key={description} className={met ? 'font-medium text-green-800' : undefined}>
        <span aria-hidden="true">{met ? '✓ ' : '○ '}</span><span className="sr-only">{met ? 'Met: ' : 'Required: '}</span>{description}
      </li>)}
  </ul>
}
