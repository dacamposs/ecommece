import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'

test('alertas apresenta carregamento antes dos dados e mantém a ação de atualização', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Alerts } = await server.ssrLoadModule('/src/Alerts.tsx')
    const tree = React.createElement(MemoryRouter, { initialEntries: ['/empresas/empresa/alertas'] }, React.createElement(Routes, null,
      React.createElement(Route, { path: '/empresas/:id/alertas', element: React.createElement(Alerts, { api: async () => [] }) })))
    const html = renderToString(tree)
    assert.match(html, /Carregando/)
    assert.match(html, /Atualizar alertas/)
    assert.doesNotMatch(html, /Nenhum alerta encontrado/)
  } finally { await server.close() }
})
