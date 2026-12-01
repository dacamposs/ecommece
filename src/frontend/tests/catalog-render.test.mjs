import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'

test('produtos inicia no catálogo com cadastro acessível e sem valores fictícios', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Catalog } = await server.ssrLoadModule('/src/Catalog.tsx')
    const page = React.createElement(MemoryRouter, { initialEntries: ['/empresas/empresa/cadastros/produtos'] }, React.createElement(Routes, null,
      React.createElement(Route, { path: '/empresas/:id/cadastros/produtos', element: React.createElement(Catalog, { api: async () => [], section: 'products' }) })))
    const html = renderToString(page)
    assert.match(html, /Novo produto/)
    assert.match(html, /Catálogo de produtos/)
    assert.match(html, /Carregando/)
    assert.match(html, /Fornecedores e histórico de preços/)
    assert.doesNotMatch(html, /Itens cadastrados/)
    assert.doesNotMatch(html, /Cadastrar produto<\/button>/)
  } finally { await server.close() }
})
