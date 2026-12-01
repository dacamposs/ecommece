export function currency(value: number, code = 'BRL') {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: code }).format(value)
}
