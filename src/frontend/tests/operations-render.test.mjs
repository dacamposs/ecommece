import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'

test('estoque e compras apresentam carregamento antes das listas', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    for (const [module, path, heading] of [['Inventory', 'estoque', 'Estoque e inventário'], ['PurchaseDrafts', 'compras', 'Compras'], ['Partners', 'socios', 'Sócios']]) {
      const { default: Page } = await server.ssrLoadModule(`/src/${module}.tsx`)
      const tree = React.createElement(MemoryRouter, { initialEntries: [`/empresas/empresa/${path}`] }, React.createElement(Routes, null,
        React.createElement(Route, { path: `/empresas/:id/${path}`, element: React.createElement(Page, { api: async () => [] }) })))
      const html = renderToString(tree)
      assert.ok(html.includes(heading))
      assert.match(html, /Carregando/)
      assert.doesNotMatch(html, /Nenhum registro encontrado/)
    }
  } finally { await server.close() }
})
