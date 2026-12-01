import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'

export function PageHeader({ title, description, actions }: { title: string; description?: string; actions?: ReactNode }) {
  return <header className="page-header"><div><h1>{title}</h1>{description && <p>{description}</p>}</div>{actions && <div>{actions}</div>}</header>
}
export function MetricCard({ title, value, description, to }: { title: string; value: string; description?: string; to?: string }) {
  return <article className="metric-card"><h2>{title}</h2><p className="metric-value">{value}</p>{description && <p>{description}</p>}{to && <Link to={to}>Ver detalhes <span aria-hidden="true">→</span></Link>}</article>
}
export function EmptyState({ children }: { children: ReactNode }) { return <p className="empty-state">{children}</p> }
export function LoadingState({ children = 'Carregando…' }: { children?: ReactNode }) { return <p role="status">{children}</p> }
