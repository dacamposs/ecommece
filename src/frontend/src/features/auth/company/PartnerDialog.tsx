import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { CurrencyInput } from '../../../shared/inputs/CurrencyInput'
import { todayInZone, maxCapitalCents, validPartner, type Partner } from './companyDraft'

export default function PartnerDialog({ currency, timeZone, onAdd, onClose }: { currency: string; timeZone: string; onAdd: (partner: Partner) => void; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const id = useId()
  const [name, setName] = useState('')
  const [joinedAt, setJoinedAt] = useState(() => todayInZone(timeZone))
  const [capitalCents, setCapitalCents] = useState(0)
  const today = todayInZone(timeZone)
  const future = joinedAt !== '' && joinedAt > today
  const valid = validPartner(name, joinedAt, capitalCents, today)
  useEffect(() => { dialog.current?.showModal() }, [])
  function submit(event: FormEvent) {
    event.preventDefault()
    if (!valid) return
    onAdd({ id: crypto.randomUUID(), name: name.trim(), joinedAt, capitalCents })
    dialog.current?.close()
  }
  return <dialog ref={dialog} className="partner-dialog" aria-labelledby={`${id}-title`} onCancel={event => event.stopPropagation()} onClose={event => { event.stopPropagation(); onClose() }}>
    <header className="partner-dialog-header"><span className="partner-dialog-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M15 20v-1a5 5 0 0 0-10 0v1m8-12a3 3 0 1 1-6 0 3 3 0 0 1 6 0Zm5 1v6m-3-3h6" /></svg></span><div><h2 id={`${id}-title`}>Novo sócio</h2><p>Informe a entrada e o capital aportado.</p></div><button type="button" className="company-icon-button" aria-label="Fechar" title="Fechar" onClick={() => dialog.current?.close()}><span aria-hidden="true">×</span></button></header>
    <form className="partner-dialog-form" onSubmit={submit}>
      <label htmlFor={`${id}-name`}>Nome do sócio<input id={`${id}-name`} autoFocus required maxLength={160} placeholder="Nome completo" value={name} onChange={e => setName(e.target.value)} /></label>
      <div className="company-fields-grid"><label htmlFor={`${id}-date`}>Data de entrada<input id={`${id}-date`} type="date" required max={today} value={joinedAt} aria-invalid={future || undefined} aria-describedby={future ? `${id}-date-error` : undefined} onChange={e => setJoinedAt(e.target.value)} />{future && <span id={`${id}-date-error`} role="alert">A data de entrada não pode ser futura</span>}</label><label htmlFor={`${id}-capital`}>Capital social<CurrencyInput id={`${id}-capital`} cents={capitalCents} currency={currency} maxCents={maxCapitalCents} onCentsChange={setCapitalCents} />{capitalCents < 0 && <span role="alert">Valor acima do limite permitido.</span>}</label></div>
      <footer className="partner-dialog-actions"><button type="button" className="company-cancel" onClick={() => dialog.current?.close()}>Cancelar</button><button type="submit" className="company-primary" disabled={!valid}>Incluir sócio</button></footer>
    </form>
  </dialog>
}
