import assert from 'node:assert/strict'
import test from 'node:test'
import React from 'react'
import { renderToString } from 'react-dom/server'
import { createServer } from 'vite'

test('tabela apresenta cabeçalhos, dados e estado vazio acessíveis', async () => {
  const server = await createServer({ server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { DataTable } = await server.ssrLoadModule('/src/design-system/DataTable.tsx')
    const props = { label: 'Produtos', rowKey: row => row.id, columns: [{ key: 'nome', title: 'Nome', render: row => row.name }] }
    const populated = renderToString(React.createElement(DataTable, { ...props, rows: [{ id: '1', name: 'Produto' }] }))
    assert.match(populated, /scope="col"/)
    assert.match(populated, /Produto/)
    assert.match(renderToString(React.createElement(DataTable, { ...props, rows: [] })), /Nenhum registro encontrado/)
  } finally { await server.close() }
})
