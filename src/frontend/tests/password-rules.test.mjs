import assert from 'node:assert/strict'
import test from 'node:test'
import { createServer } from 'vite'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

test('requisitos de senha evoluem com a digitação e confirmação', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-password-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { passwordRules } = await server.ssrLoadModule('/src/features/auth/passwordRules.ts')
    const states = (password, confirmation) => passwordRules(password, confirmation).map(rule => rule.met)
    assert.deepEqual(states('', ''), [false, false, false, false, false, false])
    assert.deepEqual(states('abc', 'abc'), [false, false, false, true, false, true])
    assert.deepEqual(states('Abcdefghijk1', 'outra'), [true, false, true, true, true, false])
    assert.deepEqual(states('Abcdefghijk1!', 'Abcdefghijk1!'), [true, true, true, true, true, true])
    assert.deepEqual(states('Abcdefghijk1!', ''), [true, true, true, true, true, false])
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})
