import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { EmptyState, LoadingState, MetricCard, PageHeader } from '../../design-system/patterns'
import type { Api } from '../../shared/api/client'
import { currency } from '../../shared/formatters'

type Company = { name: string; currency: string }
type Cash = { balance: number; pendingTotal: number }
type Alert = { id: string; message: string; resolvedAt: string | null }
type DashboardData = { company: Company; cash: Cash; alerts: Alert[] }
export default function Dashboard({ api }: { api: Api }) {
  const { id } = useParams()
  const [data, setData] = useState<DashboardData>()
  const [error, setError] = useState('')
  useEffect(() => {
    let active = true
    const root = `/api/companies/${id}`
    Promise.all([api<Company>(root), api<Cash>(`${root}/expenditures/cash`), api<Alert[]>(`${root}/alerts`)])
      .then(([company, cash, alerts]) => { if (active) setData({ company, cash, alerts }) })
      .catch(() => { if (active) setError('Não foi possível carregar a visão geral. Tente novamente.') })
    return () => { active = false }
  }, [api, id])
  const alerts = data?.alerts.filter(alert => !alert.resolvedAt) ?? []
  return <main><PageHeader title="Visão geral" description={data ? `Acompanhe a operação de ${data.company.name}.` : 'Acompanhe a operação da empresa.'} />
    {error ? <p role="alert">{error} <button type="button" onClick={() => window.location.reload()}>Tentar novamente</button></p> : !data ? <LoadingState /> : <>
      <section aria-label="Indicadores" className="metrics-grid">
        <MetricCard highlight title="Saldo em caixa" value={currency(data.cash.balance, data.company.currency)} description="Saldo disponível registrado" to={`/empresas/${id}/financeiro`} />
        <MetricCard title="Compromissos pendentes" value={currency(data.cash.pendingTotal, data.company.currency)} description="Compras e reembolsos pendentes" to={`/empresas/${id}/financeiro`} />
        <MetricCard title="Alertas em aberto" value={String(alerts.length)} description="Alertas ainda não resolvidos" to={`/empresas/${id}/alertas`} />
      </section>
      <section className="dashboard-section"><div className="section-heading"><div><h2>Alertas recentes</h2><p>Itens que podem exigir acompanhamento.</p></div><Link to={`/empresas/${id}/alertas`}>Ver todos</Link></div>{alerts.length ? <ul className="dashboard-list">{alerts.slice(0, 5).map(alert => <li key={alert.id}>{alert.message}</li>)}</ul> : <EmptyState>Nenhum alerta em aberto.</EmptyState>}</section>
      <section className="dashboard-section"><h2>Acesso rápido</h2><div className="quick-links"><Link to={`/empresas/${id}/cadastros/produtos`}>Produtos <span aria-hidden="true">→</span></Link><Link to={`/empresas/${id}/compras`}>Compras <span aria-hidden="true">→</span></Link><Link to={`/empresas/${id}/estoque`}>Estoque <span aria-hidden="true">→</span></Link><Link to={`/empresas/${id}/financeiro`}>Movimentações <span aria-hidden="true">→</span></Link></div></section>
    </>}
  </main>
}
