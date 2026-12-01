import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

test('dashboard mostra carregamento sem criar indicadores fictícios', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-dashboard-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Dashboard } = await server.ssrLoadModule('/src/features/dashboard/Dashboard.tsx')
    const html = renderToString(React.createElement(MemoryRouter, { initialEntries: ['/empresas/empresa'] },
      React.createElement(Routes, null, React.createElement(Route, { path: '/empresas/:id', element: React.createElement(Dashboard, { api: async () => { throw new Error('unexpected') } }) }))))
    assert.match(html, /Carregando/)
    assert.doesNotMatch(html, /Saldo em caixa/)
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})

test('dashboard sem empresas mostra indicadores zerados e cadastro de empresa', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-dashboard-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: EmptyDashboard } = await server.ssrLoadModule('/src/features/dashboard/EmptyDashboard.tsx')
    const html = renderToString(React.createElement(MemoryRouter, null, React.createElement(EmptyDashboard, { onLogout: () => {}, error: '' })))
    assert.match(html, /Visão geral/)
    assert.match(html, /Cadastrar empresa/)
    assert.match(html, /Saldo em caixa/)
    assert.match(html, /Compromissos pendentes/)
    assert.match(html, /Alertas em aberto/)
    assert.equal((html.match(/0,00/g) ?? []).length, 2)
    assert.match(html, /Nenhuma empresa cadastrada/)
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})
