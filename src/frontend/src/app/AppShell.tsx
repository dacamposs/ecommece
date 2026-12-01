import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet, useLocation, useNavigate, useParams } from 'react-router-dom'

type Company = { id: string; name: string }
type Api = <T>(path: string, method?: string, data?: unknown) => Promise<T>
const groups = [
  { label: 'Principal', items: [['', 'Visão geral']] },
  { label: 'Operação', items: [['cadastros/produtos', 'Produtos'], ['cadastros/insumos', 'Insumos e embalagens'], ['cadastros/categorias', 'Categorias'], ['cadastros/fornecedores', 'Fornecedores'], ['estoque', 'Estoque'], ['compras', 'Compras'], ['producao', 'Produção e kits'], ['precos', 'Precificação'], ['alertas', 'Alertas']] },
  { label: 'Financeiro', items: [['financeiro', 'Movimentações'], ['socios', 'Sócios'], ['aportes', 'Aportes'], ['aplicacoes', 'Aplicações']] },
  { label: 'Administração', items: [['configuracoes', 'Configurações']] },
]
const appName = 'Gestão comercial'
export default function AppShell({ api }: { api: Api }) {
  const { id } = useParams()
  const navigate = useNavigate()
  const location = useLocation()
  const [companies, setCompanies] = useState<Company[] | null>(null)
  const [menuOpen, setMenuOpen] = useState(false)
  const [collapsed, setCollapsed] = useState(false)
  const [error, setError] = useState('')
  useEffect(() => {
    let active = true
    api<Company[]>('/api/companies').then(data => { if (active) setCompanies(data) }).catch(e => { if (!active) return; if (e.status === 401) navigate('/login', { replace: true }); else setError('Não foi possível carregar as empresas.') })
    return () => { active = false }
  }, [api, navigate])
  const authorized = companies?.some(company => company.id === id) ?? false
  const base = `/empresas/${id}`
  const current = groups.flatMap(group => group.items).find(([path]) => path ? location.pathname.startsWith(`${base}/${path}`) : location.pathname === base)?.[1] ?? 'Empresa'
  return <div className={`app-shell${collapsed ? ' is-collapsed' : ''}${menuOpen ? ' menu-open' : ''}`}>
    <a className="skip-link" href="#conteudo">Ir para o conteúdo</a>
    {menuOpen && <button className="sidebar-backdrop" aria-label="Fechar menu" onClick={() => setMenuOpen(false)} />}
    <aside className="sidebar" aria-label="Navegação principal">
      <div className="sidebar-brand"><Link to={base} className="brand"><span className="brand-mark" aria-hidden="true">G</span><span className="sidebar-text">{appName}</span></Link><button className="collapse-button" type="button" aria-label={collapsed ? 'Expandir menu' : 'Recolher menu'} onClick={() => setCollapsed(!collapsed)}>{collapsed ? '›' : '‹'}</button></div>
      <div className="company-picker"><label htmlFor="active-company" className="sidebar-text">Empresa ativa</label><select id="active-company" aria-label="Empresa ativa" value={companies?.some(c => c.id === id) ? id : ''} onChange={e => { setMenuOpen(false); navigate(`/empresas/${e.target.value}`) }}><option value="" disabled>Selecione</option>{companies?.map(c => <option value={c.id} key={c.id}>{c.name}</option>)}</select>{error && <p role="alert">{error}</p>}</div>
      <nav>{groups.map(group => <div className="nav-group" key={group.label}><div className="nav-heading sidebar-text">{group.label}</div>{group.items.map(([path, label]) => <NavLink key={path} end={!path} to={path ? `${base}/${path}` : base} title={collapsed ? label : undefined} onClick={() => setMenuOpen(false)} className={({ isActive }) => `nav-item${isActive ? ' active' : ''}`}><span className="nav-indicator" aria-hidden="true"/><span className="sidebar-text">{label}</span></NavLink>)}</div>)}</nav>
      <Link className="sidebar-footer sidebar-text" to="/empresas">Todas as empresas</Link>
    </aside>
    <div className="app-body"><header className="topbar"><button className="mobile-menu" type="button" aria-label="Abrir menu" aria-expanded={menuOpen} onClick={() => setMenuOpen(true)}>☰</button><span className="breadcrumb">{companies?.find(c => c.id === id)?.name ?? 'Empresa'} <span aria-hidden="true">/</span> <strong>{current}</strong></span><Link to="/perfil">Meu perfil</Link><Link to="/empresas">Trocar empresa</Link></header><div id="conteudo" className="page-content" tabIndex={-1}>{error ? <main><p role="alert">{error}</p><Link to="/empresas">Voltar às empresas</Link></main> : companies === null ? <main><p role="status">Carregando empresa…</p></main> : authorized ? <Outlet key={id}/> : <main><h1>Empresa indisponível</h1><p>Selecione uma empresa à qual você tenha acesso.</p><Link to="/empresas">Voltar às empresas</Link></main>}</div></div>
  </div>
}
