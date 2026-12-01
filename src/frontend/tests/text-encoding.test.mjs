import assert from 'node:assert/strict'
import test from 'node:test'
import { readFile } from 'node:fs/promises'

test('textos das páginas migradas preservam acentos e rótulos', async () => {
  const files = ['src/Catalog.tsx', 'src/Movements.tsx', 'src/app/AppShell.tsx']
  const source = (await Promise.all(files.map(file => readFile(new URL(`../${file}`, import.meta.url), 'utf8')))).join('\n')
  for (const text of ['Preço', 'Situação', 'Movimentações', 'Histórico de movimentações', 'Empresa indisponível']) assert.ok(source.includes(text), `Texto ausente: ${text}`)
  assert.doesNotMatch(source, /(?:Movimenta\?\?es|Situa\?\?o|indispon\?vel)/)
})
