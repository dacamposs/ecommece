import { useId } from 'react'
import { initials, partnerPercentage, type Partner } from './companyDraft'
import { formatCents } from '../../../shared/inputs/currency'
export default function PartnerCard({ partner, color, total, currency, onRemove, disabled = false }: { partner: Partner; color: string; total: number; currency: string; onRemove: () => void; disabled?: boolean }) {
  const nameId = useId()
  const [year, month, day] = partner.joinedAt.split('-')
  return <article className="partner-card"><div className="partner-card-top"><span className="partner-avatar" style={{ backgroundColor: color }} aria-hidden="true">{initials(partner.name)}</span><div className="partner-card-name"><strong id={nameId} title={partner.name}>{partner.name}</strong><span>Entrada em {day}/{month}/{year}</span></div><button type="button" className="company-icon-button partner-remove" aria-label="Excluir sócio" aria-describedby={nameId} title="Excluir sócio" disabled={disabled} onClick={onRemove}><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 7h16M9 7V4h6v3m3 0-1 13H7L6 7m4 4v5m4-5v5" /></svg></button></div><div className="partner-card-capital"><strong>{formatCents(partner.capitalCents, currency)}</strong><span>{partnerPercentage(partner, total)}%</span></div></article>
}
