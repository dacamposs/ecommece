import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter } from 'react-router-dom'
import { createServer } from 'vite'

test('acesso oferece preenchimento automático seguro e não expõe senha', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Auth } = await server.ssrLoadModule('/src/features/auth/Auth.tsx')
    const html = renderToString(React.createElement(MemoryRouter, null, React.createElement(Auth)))
    assert.match(html, /autoComplete="email"/)
    assert.match(html, /autoComplete="current-password"/)
    assert.match(html, /type="password"/)
    assert.match(html, /Acessar minha conta/)
    const register = renderToString(React.createElement(MemoryRouter, null, React.createElement(Auth, { register: true })))
    assert.match(register, /autoComplete="new-password"/)
  } finally { await server.close() }
})

test('seleção de empresa não exibe operações antes de carregar', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Companies } = await server.ssrLoadModule('/src/features/auth/Companies.tsx')
    const html = renderToString(React.createElement(MemoryRouter, { initialEntries: ['/empresas'] }, React.createElement(Companies)))
    assert.match(html, /role="dialog"/)
    assert.match(html, /Carregando empresas/)
    assert.doesNotMatch(html, /Acessar empresa/)
  } finally { await server.close() }
})
