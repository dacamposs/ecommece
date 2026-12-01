import type { ReactNode } from 'react'
import { EmptyState, LoadingState } from './patterns'

export type Column<T> = { key: string; title: string; render: (row: T) => ReactNode; numeric?: boolean }
export function DataTable<T>({ columns, rows, rowKey, label, loading = false, empty = 'Nenhum registro encontrado.' }: {
  columns: Column<T>[]; rows: T[]; rowKey: (row: T) => string; label: string; loading?: boolean; empty?: string
}) {
  if (loading) return <LoadingState />
  if (!rows.length) return <EmptyState>{empty}</EmptyState>
  return <div className="table-scroll" tabIndex={0} role="region" aria-label={label}><table><thead><tr>{columns.map(column => <th key={column.key} scope="col" className={column.numeric ? 'numeric' : undefined}>{column.title}</th>)}</tr></thead><tbody>{rows.map(row => <tr key={rowKey(row)}>{columns.map(column => <td key={column.key} className={column.numeric ? 'numeric' : undefined}>{column.render(row)}</td>)}</tr>)}</tbody></table></div>
}
export function StatusBadge({ children, tone = 'neutral' }: { children: ReactNode; tone?: 'neutral' | 'success' | 'warning' | 'danger' | 'info' }) {
  return <span className={`status-badge status-${tone}`}>{children}</span>
}
export function FilterBar({ children }: { children: ReactNode }) { return <div className="filter-bar" role="search">{children}</div> }
