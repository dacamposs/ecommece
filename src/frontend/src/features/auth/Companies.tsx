import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { api, ApiError } from '../../shared/api/client'
import EmptyDashboard from '../dashboard/EmptyDashboard'
import CompanyCreateDialog from './CompanyCreateDialog'

type Company = { id: string; name: string; role: string }
export default function Companies({ showCreate = false }: { showCreate?: boolean }) {
  const [companies, setCompanies] = useState<Company[] | null>(null)
  const [selected, setSelected] = useState('')
  const [search, setSearch] = useState('')
  const [error, setError] = useState('')
  const [logoutError, setLogoutError] = useState('')
  const [loading, setLoading] = useState(true)
  const navigate = useNavigate()
  const location = useLocation()
  const autoSelect = Boolean((location.state as { autoSelect?: boolean } | null)?.autoSelect)
  const [attempt, setAttempt] = useState(0)
  useEffect(() => {
    let active = true
    api<Company[]>('/api/companies').then(result => {
      if (!active) return
      if (autoSelect && result.length === 1) { navigate(`/empresas/${result[0].id}`, { replace: true }); return }
      setCompanies(result)
    }).catch(e => {
      if (!active) return
      if (e instanceof ApiError && e.status === 401) navigate('/login', { replace: true })
      else setError('Não foi possível carregar suas empresas. Verifique a conexão e tente novamente.')
    }).finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [autoSelect, navigate, attempt])
  function retry() { setLoading(true); setError(''); setAttempt(value => value + 1) }
  async function logout() { setLogoutError(''); try { await api('/api/auth/logout', 'POST'); navigate('/login', { replace: true }) } catch { setLogoutError('N\u00e3o foi poss\u00edvel sair. Tente novamente.') } }
  const dialog = showCreate && !loading && !error ? <CompanyCreateDialog onClose={() => navigate('/empresas', { replace: true })} /> : null
  if (!loading && !error && companies?.length === 0) return <><EmptyDashboard onLogout={() => void logout()} error={logoutError} />{dialog}</>
  const visible = companies?.filter(company => company.name.toLocaleLowerCase('pt-BR').includes(search.trim().toLocaleLowerCase('pt-BR'))) ?? []
  return <><main className="company-screen"><div className="company-dialog" role="dialog" aria-modal="true" aria-labelledby="company-title" aria-describedby="company-description"><div className="company-dialog-icon" aria-hidden="true">▦</div><h1 id="company-title">Qual empresa vamos gerenciar?</h1><p id="company-description">Selecione a empresa que deseja acessar agora.</p>
    {loading ? <p role="status">Carregando empresas…</p> : error ? <div role="alert"><p>{error}</p><button type="button" className="button-secondary" onClick={retry}>Tentar novamente</button></div> : <>
      {companies && companies.length > 6 && <label className="company-search">Pesquisar empresa<input type="search" value={search} onChange={e => setSearch(e.target.value)} placeholder="Nome da empresa" /></label>}
      <fieldset className="company-list"><legend className="visually-hidden">Empresas disponíveis</legend>{visible.map(company => <label key={company.id} className={`company-option${selected === company.id ? ' selected' : ''}`}><input type="radio" name="company" value={company.id} checked={selected === company.id} onChange={() => setSelected(company.id)} /><span className="company-avatar" aria-hidden="true">{company.name.trim().slice(0, 2).toLocaleUpperCase('pt-BR')}</span><span className="company-info"><strong>{company.name}</strong><small>{company.role === 'Owner' ? 'Proprietário' : company.role === 'Admin' ? 'Administrador' : company.role}</small></span></label>)}{visible.length === 0 && <p>Nenhuma empresa encontrada.</p>}</fieldset><button className="company-access" type="button" disabled={!selected} onClick={() => navigate(`/empresas/${selected}`, { replace: true })}>Acessar empresa <span aria-hidden="true">→</span></button><Link className="company-create" to="/empresas/nova">Cadastrar empresa</Link>
    </>}
    {logoutError && <p role="alert">{logoutError}</p>}<Link className="company-create" to="/perfil">Meu perfil</Link><button type="button" className="company-logout" onClick={() => void logout()}>Sair da conta</button></div></main>{dialog}</>
}
