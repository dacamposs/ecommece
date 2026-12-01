import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter } from 'react-router-dom'
import { createServer } from 'vite'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

test('acesso oferece preenchimento automático seguro e não expõe senha', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-vite-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Auth } = await server.ssrLoadModule('/src/features/auth/Auth.tsx')
    const html = renderToString(React.createElement(MemoryRouter, null, React.createElement(Auth)))
    assert.match(html, /autoComplete="email"/)
    assert.match(html, /autoComplete="current-password"/)
    assert.match(html, /type="password"/)
    assert.match(html, /Acessar minha conta/)
    const register = renderToString(React.createElement(MemoryRouter, null, React.createElement(Auth, { register: true })))
    assert.match(register, /Criar conta/)
    assert.match(register, /Telefone celular/)
    assert.match(register, /Confirmação de senha/)
    assert.match(register, /autoComplete="new-password"/)
    assert.match(register, /autoComplete="off"/)
    assert.equal((register.match(/value=""/g) ?? []).length, 7)
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})

test('seleção de empresa não exibe operações antes de carregar', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-vite-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Companies } = await server.ssrLoadModule('/src/features/auth/Companies.tsx')
    const html = renderToString(React.createElement(MemoryRouter, { initialEntries: ['/empresas'] }, React.createElement(Companies)))
    assert.match(html, /role="dialog"/)
    assert.match(html, /Carregando empresas/)
    assert.doesNotMatch(html, /Acessar empresa/)
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})

test('cadastro de empresa apresenta sócios e capital como opcionais', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-vite-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: CompanyCreateDialog } = await server.ssrLoadModule('/src/features/auth/CompanyCreateDialog.tsx')
    const html = renderToString(React.createElement(MemoryRouter, null, React.createElement(CompanyCreateDialog, { onClose: () => {} })))
    assert.match(html, /<dialog/)
    assert.match(html, /Cadastrar empresa/)
    assert.match(html, /Sócios · (?:<!-- -->)?0/)
    assert.match(html, /Incluir sócio/)
    assert.match(html, /Nenhum sócio cadastrado/)
    assert.match(html, /Opcional/)
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})
