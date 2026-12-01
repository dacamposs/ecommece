export function currency(value: number, code = 'BRL') {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: code }).format(value)
}

export function decimal(value: number) {
  return new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value)
}
