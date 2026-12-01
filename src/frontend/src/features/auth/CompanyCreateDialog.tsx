import { useEffect, useRef, useState, type FormEvent } from 'react'
import { createPortal } from 'react-dom'
import { useNavigate } from 'react-router-dom'
import { api, ApiError } from '../../shared/api/client'
import { formatCents } from '../../shared/inputs/currency'
import PartnerDialog from './company/PartnerDialog'
import PartnerCard from './company/PartnerCard'
import { isOwnDialogEvent } from './company/dialogEvents'
import { addPartner, removePartner, companyPayload, partnerColors, partnerPercentage, partnerTotal, todayInZone, validPartner, type Partner } from './company/companyDraft'

export default function CompanyCreateDialog({ onClose }: { onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const submitting = useRef(false)
  const navigate = useNavigate()
  const [name, setName] = useState('')
  const [currency, setCurrency] = useState('BRL')
  const [timeZone, setTimeZone] = useState('America/Sao_Paulo')
  const [partners, setPartners] = useState<Partner[]>([])
  const [partnerOpen, setPartnerOpen] = useState(false)
  const [busy, setBusy] = useState(false)
  const [uncertain, setUncertain] = useState(false)
  const [error, setError] = useState('')
  const total = partnerTotal(partners)
  useEffect(() => { dialog.current?.showModal() }, [])
  const dirty = name.trim().length > 0 || currency !== 'BRL' || timeZone !== 'America/Sao_Paulo' || partners.length > 0
  function requestClose() {
    if (busy) return
    if (!uncertain && dirty && !window.confirm('Descartar as alterações do cadastro da empresa?')) return
    dialog.current?.close()
  }
  async function submit(event: FormEvent) {
    event.preventDefault()
    if (submitting.current || uncertain) return
    if (!name.trim()) { setError('Informe o nome da empresa.'); return }
    if (partners.some(partner => !validPartner(partner.name, partner.joinedAt, partner.capitalCents, todayInZone(timeZone)))) { setError('Confira os sócios e as datas de entrada no fuso horário selecionado.'); return }
    submitting.current = true; setBusy(true); setError('')
    try {
      const result = await api<{ id: string }>('/api/companies', 'POST', companyPayload(name, currency, timeZone, partners))
      navigate(`/empresas/${result.id}`, { replace: true })
    } catch (err) {
      if (!(err instanceof ApiError) || err.status >= 500) { setUncertain(true); setError('Não foi possível confirmar o cadastro. Consulte suas empresas antes de tentar novamente.') }
      else setError((err as Error).message)
    } finally { submitting.current = false; setBusy(false) }
  }
  return <dialog ref={dialog} className="company-create-dialog" aria-labelledby="create-company-title" onClose={e => { if (isOwnDialogEvent(e)) onClose() }} onCancel={e => { if (isOwnDialogEvent(e)) { e.preventDefault(); requestClose() } }}>
    <div className="company-modal-layout">
      <aside className="company-summary"><span className="company-building-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M4 21h16M6 21V5l6-3 6 3v16M9 8h1m4 0h1M9 12h1m4 0h1m-4 9v-5h2v5" /></svg></span><span className="company-create-kicker">COMECE POR AQUI</span><h2 id="create-company-title">Cadastrar empresa</h2><p>Organize seu negócio e registre o capital inicial dos sócios.</p><div className="capital-summary"><span>Capital social integralizado</span><strong>{formatCents(total, currency)}</strong>{partners.length ? <><div className="capital-bar" aria-hidden="true">{partners.map((p, i) => <span key={p.id} style={{ background: partnerColors[i % partnerColors.length], width: `${total ? p.capitalCents / total * 100 : 0}%` }} />)}</div><ul>{partners.map((p, i) => <li key={p.id}><span className="capital-dot" style={{ background: partnerColors[i % partnerColors.length] }} aria-hidden="true" /><span>{p.name}</span><strong>{partnerPercentage(p, total)}%</strong></li>)}</ul></> : <p>Nenhum sócio informado ainda.</p>}</div></aside>
      <div className="company-form-panel"><button type="button" className="company-icon-button company-close" aria-label="Fechar" title="Fechar" disabled={busy} onClick={requestClose}><span aria-hidden="true">×</span></button>
        <form onSubmit={submit} className="company-create-form"><section><h3>1 · Dados da empresa</h3><label>Nome da empresa<input autoFocus required disabled={busy || uncertain} maxLength={160} placeholder="Ex.: Padaria Bom Dia Ltda." value={name} onChange={e => setName(e.target.value)} /></label><div className="company-fields-grid"><label>Moeda<select disabled={busy || uncertain} value={currency} onChange={e => setCurrency(e.target.value)}><option value="BRL">BRL — Real</option><option value="USD">USD — Dólar</option><option value="EUR">EUR — Euro</option></select></label><label>Fuso horário<select disabled={busy || uncertain} value={timeZone} onChange={e => setTimeZone(e.target.value)}><option value="America/Sao_Paulo">America/Sao_Paulo</option><option value="America/Manaus">America/Manaus</option><option value="America/Rio_Branco">America/Rio_Branco</option><option value="America/Noronha">America/Noronha</option><option value="UTC">UTC</option></select></label></div></section>
          <section><div className="company-partners-heading"><div><h3>2 · Sócios · {partners.length}</h3><p>Opcional. O capital será registrado como aporte integralizado.</p></div><button type="button" className="company-add-partner" aria-label="Incluir sócio" title="Incluir sócio" disabled={busy || uncertain || partners.length >= 50} onClick={() => setPartnerOpen(true)}><span aria-hidden="true">+</span></button></div>{partners.length ? <div className="partner-grid">{partners.map((partner, index) => <PartnerCard key={partner.id} partner={partner} color={partnerColors[index % partnerColors.length]} total={total} currency={currency} disabled={busy || uncertain} onRemove={() => setPartners(current => removePartner(current, partner.id))} />)}</div> : <div className="partner-empty"><strong>Nenhum sócio cadastrado</strong><p>Toque no + para incluir quem participa do capital.</p></div>}</section>
          {error && <p role="alert">{error}</p>}<footer className="company-modal-actions"><button type="button" className="company-cancel" disabled={busy} onClick={requestClose}>{uncertain ? 'Ver empresas' : 'Cancelar'}</button><button type="submit" className="company-primary" disabled={busy || uncertain}>{busy ? 'Salvando…' : 'Cadastrar empresa'}</button></footer>
        </form>
      </div>
    </div>
    {partnerOpen && createPortal(<PartnerDialog currency={currency} timeZone={timeZone} onClose={() => setPartnerOpen(false)} onAdd={partner => setPartners(current => addPartner(current, partner))} />, document.body)}
  </dialog>
}
