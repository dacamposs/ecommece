export type Partner = { id: string; name: string; joinedAt: string; capitalCents: number }
export const partnerColors = ['#7C5CFF', '#F59E0B', '#14B8A6', '#EC4899', '#3B82F6', '#84CC16']
export const maxCapitalCents = 99999999999999

export function todayInZone(timeZone: string) {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date())
  const get = (type: string) => parts.find(part => part.type === type)?.value ?? ''
  return `${get('year')}-${get('month')}-${get('day')}`
}
export function addPartner(partners: Partner[], partner: Partner) { return [...partners, partner] }
export function removePartner(partners: Partner[], id: string) { return partners.filter(partner => partner.id !== id) }
export function validPartner(name: string, joinedAt: string, capitalCents: number, today: string) {
  const date = /^\d{4}-\d{2}-\d{2}$/.test(joinedAt) ? new Date(`${joinedAt}T00:00:00Z`) : null
  const validDate = date !== null && !Number.isNaN(date.valueOf()) && date.toISOString().slice(0, 10) === joinedAt
  return name.trim().length > 0 && name.trim().length <= 160 && validDate && joinedAt <= today && Number.isSafeInteger(capitalCents) && capitalCents > 0 && capitalCents <= maxCapitalCents
}
export function partnerTotal(partners: Partner[]) { return partners.reduce((sum, p) => sum + p.capitalCents, 0) }
export function partnerPercentage(partner: Partner, total: number) { return total > 0 ? Math.round(partner.capitalCents / total * 100) : 0 }
export function companyPayload(name: string, currency: string, timeZone: string, partners: Partner[]) {
  return { name: name.trim(), currency, timeZone, partners: partners.map(p => ({ name: p.name, personType: 'Individual', joinedAt: p.joinedAt, initialCapital: p.capitalCents / 100, capitalEffectiveDate: p.joinedAt })) }
}
export function initials(name: string) { return name.trim().split(/\s+/).slice(0, 2).map(word => word[0].toLocaleUpperCase('pt-BR')).join('') }
