import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { DataTable, FilterBar, StatusBadge } from './design-system/DataTable'
import { PageHeader } from './design-system/patterns'
import type { Api } from './shared/api/client'

type Alert = { id: string; message: string; acknowledgedAt: string | null; resolvedAt: string | null; productId: string }
type Product = { id: string; name: string }
export default function Alerts({ api }: { api: Api }) {
  const { id } = useParams()
  const base = `/api/companies/${id}`
  const [items, setItems] = useState<Alert[]>([])
  const [products, setProducts] = useState<Product[]>([])
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [showHistory, setShowHistory] = useState(false)
  async function load() {
    const [alerts, catalog] = await Promise.all([api<Alert[]>(`${base}/alerts`), api<Product[]>(`${base}/catalog/products`)])
    setItems(alerts); setProducts(catalog)
  }
  useEffect(() => {
    let active = true
    Promise.all([api<Alert[]>(`${base}/alerts`), api<Product[]>(`${base}/catalog/products`)])
      .then(([alerts, catalog]) => { if (active) { setItems(alerts); setProducts(catalog) } })
      .catch(e => { if (active) setError(e.message) })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [api, base])
  async function perform(path: string, method: string) {
    if (busy) return
    setBusy(true); setError('')
    try { await api(path, method); await load() } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }
  return <main><Link to={`/empresas/${id}`}>← Empresa</Link><PageHeader title="Alertas" description="Acompanhe os alertas de produtos da empresa." actions={<button type="button" disabled={busy} onClick={() => void perform(`${base}/alerts/refresh`, 'POST')}>{busy ? 'Aguarde…' : 'Atualizar alertas'}</button>} />
    {error && <p role="alert">{error}</p>}
    <FilterBar><label className="checkbox-label"><input type="checkbox" checked={showHistory} onChange={e => setShowHistory(e.target.checked)} /> Mostrar resolvidos</label></FilterBar>
    {(!error || items.length > 0) && <DataTable label="Alertas" loading={loading} rows={items.filter(alert => showHistory || !alert.resolvedAt)} rowKey={alert => alert.id} empty="Nenhum alerta encontrado." columns={[
      { key: 'product', title: 'Produto', render: alert => products.find(product => product.id === alert.productId)?.name ?? 'Produto' },
      { key: 'message', title: 'Alerta', render: alert => alert.message },
      { key: 'status', title: 'Situação', render: alert => <StatusBadge tone={alert.resolvedAt ? 'success' : alert.acknowledgedAt ? 'info' : 'warning'}>{alert.resolvedAt ? 'Resolvido' : alert.acknowledgedAt ? 'Ciente' : 'Pendente'}</StatusBadge> },
      { key: 'actions', title: 'Ações', render: alert => !alert.acknowledgedAt && !alert.resolvedAt && <button type="button" className="button-secondary" disabled={busy} onClick={() => void perform(`${base}/alerts/${alert.id}/acknowledge`, 'PATCH')}>Marcar como ciente</button> },
    ]} />}
  </main>
}
