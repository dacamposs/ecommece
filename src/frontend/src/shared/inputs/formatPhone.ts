// The API accepts 10–15 digits and an optional international prefix. Keep all digits.
export function formatPhone(value: string): string {
  const digits = value.replace(/\D/g, '')
  if (value.trimStart().startsWith('+')) return `+${digits}`
  if (digits.length > 11) return digits
  if (digits.length <= 2) return digits ? `(${digits}` : ''
  const area = digits.slice(0, 2)
  const number = digits.slice(2)
  return `(${area}) ${number.slice(0, 5)}${number.length > 5 ? `-${number.slice(5)}` : ''}`
}

