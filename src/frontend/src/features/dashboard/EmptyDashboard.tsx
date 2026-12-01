import { Link, useNavigate } from 'react-router-dom'
import { EmptyState, MetricCard, PageHeader } from '../../design-system/patterns'
import { currency } from '../../shared/formatters'

export default function EmptyDashboard({ onLogout, error }: { onLogout: () => void; error: string }) {
  const navigate = useNavigate()
  return <div className="app-shell empty-dashboard"><div className="app-body">
    <header className="topbar"><strong>Gestão comercial</strong><Link to="/perfil">Meu perfil</Link><button type="button" className="button-secondary" onClick={onLogout}>Sair da conta</button></header>
    <div className="page-content"><main>
      <PageHeader title="Visão geral" description="Cadastre sua primeira empresa para começar a acompanhar sua operação." actions={<button type="button" onClick={() => navigate('/empresas/nova')}>Cadastrar empresa</button>} />
      {error && <p role="alert">{error}</p>}
      <section aria-label="Indicadores" className="metrics-grid">
        <MetricCard highlight title="Saldo em caixa" value={currency(0)} description="Nenhuma empresa cadastrada" />
        <MetricCard title="Compromissos pendentes" value={currency(0)} description="Nenhuma empresa cadastrada" />
        <MetricCard title="Alertas em aberto" value="0" description="Nenhuma empresa cadastrada" />
      </section>
      <section className="dashboard-section"><h2>Alertas recentes</h2><EmptyState>Cadastre uma empresa para acompanhar seus alertas.</EmptyState></section>
    </main></div>
  </div></div>
}
