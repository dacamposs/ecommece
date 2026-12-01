import { useState, type InputHTMLAttributes } from 'react'
import { formatCents, parseCents } from './currency'

type Props = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'type'> & { cents: number; currency: string; maxCents: number; onCentsChange: (value: number) => void }
export function CurrencyInput({ cents, currency, maxCents, onCentsChange, ...props }: Props) {
  const [overflow, setOverflow] = useState<string | null>(null)
  return <input {...props} type="text" inputMode="numeric" aria-invalid={overflow !== null || props['aria-invalid']} value={overflow ?? formatCents(cents, currency)} onChange={e => {
    const raw = e.target.value
    const amount = parseCents(raw)
    if (amount > maxCents) { setOverflow(raw); onCentsChange(-1) }
    else { setOverflow(null); onCentsChange(amount) }
  }} />
}
