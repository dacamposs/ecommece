import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'

test('shell não renderiza dados da empresa antes de validar acesso', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: AppShell } = await server.ssrLoadModule('/src/app/AppShell.tsx')
    const tree = React.createElement(MemoryRouter, { initialEntries: ['/empresas/empresa/financeiro'] }, React.createElement(Routes, null,
      React.createElement(Route, { element: React.createElement(AppShell, { api: async () => [] }) },
        React.createElement(Route, { path: '/empresas/:id/financeiro', element: React.createElement('p', null, 'Dados privados') }))))
    const html = renderToString(tree)
    assert.match(html, /Carregando empresa/)
    assert.doesNotMatch(html, /Dados privados/)
  } finally { await server.close() }
})
