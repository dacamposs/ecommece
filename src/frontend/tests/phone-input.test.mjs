import assert from 'node:assert/strict'
import test from 'node:test'
import { createServer } from 'vite'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

test('formata celular brasileiro sem perder telefones internacionais', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-phone-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { formatPhone } = await server.ssrLoadModule('/src/shared/inputs/formatPhone.ts')
    assert.equal(formatPhone(''), '')
    assert.equal(formatPhone('1'), '(1')
    assert.equal(formatPhone('11987654321'), '(11) 98765-4321')
    assert.equal(formatPhone('(11) 98765-4321'), '(11) 98765-4321')
    assert.equal(formatPhone('+55 (11) 98765-4321'), '+5511987654321')
    assert.equal(formatPhone('5511987654321'), '5511987654321')
    assert.equal(formatPhone('119876543219999'), '119876543219999')
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})
