import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'

test('abre a ficha técnica de um produto sem estimativa carregada', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { default: Production } = await server.ssrLoadModule('/src/Production.tsx')
    const api = async () => { throw new Error('A renderização inicial não deve fazer chamadas à API') }
    const element = React.createElement(MemoryRouter, { initialEntries: ['/empresas/empresa/producao?produto=produto'] },
      React.createElement(Routes, null,
        React.createElement(Route, { path: '/empresas/:id/producao', element: React.createElement(Production, { api }) })))
    const html = renderToString(element)
    assert.match(html, /Ficha técnica: vincular insumos/)
    assert.match(html, /Custo estimado da ficha vigente/)
  } finally {
    await server.close()
  }
})
