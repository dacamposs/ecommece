export function formatCents(cents: number, currency: string) {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency }).format(cents / 100)
}
export function parseCents(raw: string) {
  const digits = raw.replace(/\D/g, '').replace(/^0+/, '')
  if (!digits) return 0
  const amount = Number(digits)
  return Number.isSafeInteger(amount) ? amount : Number.POSITIVE_INFINITY
}
