import assert from 'node:assert/strict'
import test from 'node:test'
import { createServer } from 'vite'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import React from 'react'
import { renderToString } from 'react-dom/server'

test('incluir, excluir, validar e enviar sócios preserva valores e participação', async () => {
  const cacheDir = mkdtempSync(join(tmpdir(), 'commerce-company-'))
  const server = await createServer({ configLoader: 'runner', cacheDir, server: { middlewareMode: true, hmr: false }, appType: 'custom' })
  try {
    const { addPartner, removePartner, partnerTotal, partnerPercentage, validPartner, companyPayload } = await server.ssrLoadModule('/src/features/auth/company/companyDraft.ts')
    const { formatCents, parseCents } = await server.ssrLoadModule('/src/shared/inputs/currency.ts')
    const { default: PartnerDialog } = await server.ssrLoadModule('/src/features/auth/company/PartnerDialog.tsx')
    const { default: PartnerCard } = await server.ssrLoadModule('/src/features/auth/company/PartnerCard.tsx')
    const { isOwnDialogEvent } = await server.ssrLoadModule('/src/features/auth/company/dialogEvents.ts')
    const companyDialog = new EventTarget()
    const partnerDialog = new EventTarget()
    assert.equal(isOwnDialogEvent({ target: partnerDialog, currentTarget: companyDialog }), false)
    assert.equal(isOwnDialogEvent({ target: companyDialog, currentTarget: companyDialog }), true)
    const ana = { id: '1', name: 'Ana Silva', joinedAt: '2025-01-01', capitalCents: 5000000 }
    const bia = { id: '2', name: 'Bia', joinedAt: '2025-01-02', capitalCents: 2500000 }
    assert.equal(validPartner('  ', ana.joinedAt, ana.capitalCents, '2025-01-02'), false)
    assert.equal(validPartner(ana.name, '2025-02-30', ana.capitalCents, '2025-03-01'), false)
    assert.equal(validPartner(ana.name, '2025-01-03', ana.capitalCents, '2025-01-02'), false)
    assert.equal(validPartner(ana.name, ana.joinedAt, 0, '2025-01-02'), false)
    assert.equal(validPartner(ana.name, ana.joinedAt, ana.capitalCents, '2025-01-02'), true)
    const partners = addPartner(addPartner([], ana), bia)
    assert.equal(partnerTotal(partners), 7500000)
    assert.equal(partnerPercentage(ana, partnerTotal(partners)), 67)
    assert.equal(partnerPercentage(ana, 0), 0)
    assert.deepEqual(removePartner(partners, ana.id), [bia])
    assert.equal(partnerTotal(removePartner(partners, ana.id)), 2500000)
    assert.equal(parseCents('R$ 50.000,00'), 5000000)
    assert.equal(parseCents('999999999999999999999999'), Number.POSITIVE_INFINITY)
    assert.match(formatCents(5000000, 'BRL'), /50\.000,00/)
    assert.deepEqual(companyPayload(' Empresa ', 'BRL', 'America/Sao_Paulo', [ana]), { name: 'Empresa', currency: 'BRL', timeZone: 'America/Sao_Paulo', partners: [{ name: 'Ana Silva', personType: 'Individual', joinedAt: '2025-01-01', initialCapital: 50000, capitalEffectiveDate: '2025-01-01' }] })
    const popup = renderToString(React.createElement(PartnerDialog, { currency: 'BRL', timeZone: 'America/Sao_Paulo', onAdd: () => {}, onClose: () => {} }))
    assert.match(popup, /Novo sócio/)
    assert.match(popup, /Incluir sócio/)
    assert.match(popup, /disabled/)
    const card = renderToString(React.createElement(PartnerCard, { partner: ana, color: '#7C5CFF', total: 7500000, currency: 'BRL', onRemove: () => {} }))
    assert.match(card, /Ana Silva/)
    assert.match(card, /67(?:<!-- -->)?%/)
    assert.match(card, /Excluir sócio/)
  } finally { await server.close(); rmSync(cacheDir, { recursive: true, force: true }) }
})
