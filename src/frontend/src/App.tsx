import { useEffect, useState, type FormEvent } from 'react'
import { BrowserRouter, Link, Navigate, Route, Routes, useNavigate, useParams } from 'react-router-dom'
import './App.css'
import AppShell from './app/AppShell'
import Partners from './Partners'
import Contributions from './Contributions'
import Expenditures from './Expenditures'
import Movements from './Movements'
import Catalog from './Catalog'
import PurchaseDrafts from './PurchaseDrafts'
import Inventory from './Inventory'
import Production from './Production'
import Pricing from './Pricing'
import Alerts from './Alerts'

type Company = { id: string; name: string; role: string; currency: string; timeZone: string }
class ApiError extends Error { readonly status: number; constructor(message: string, status: number) { super(message); this.status = status } }
async function api<T>(path: string, method = 'GET', data?: unknown): Promise<T> {
  const headers: Record<string, string> = {}
  if (method !== 'GET') {
    const csrf = await fetch('/api/csrf', { credentials: 'same-origin' })
    if (!csrf.ok) throw new Error('Não foi possível obter o token de segurança.')
    headers['X-CSRF-TOKEN'] = (await csrf.json()).token
    headers['Content-Type'] = 'application/json'
  }
  const response = await fetch(path, { method, headers, credentials: 'same-origin', body: data === undefined ? undefined : JSON.stringify(data) })
  if (!response.ok) {
    const body = await response.json().catch(() => ({}))
    const errors = body.errors ? Object.values(body.errors).flat().join(' ') : ''
    throw new ApiError(errors || body.title || (response.status === 401 ? 'E-mail ou senha inválidos, ou sessão expirada.' : 'Não foi possível concluir a operação.'), response.status)
  }
  const text = await response.text()
  return text ? JSON.parse(text) as T : undefined as T
}
function Auth({ register = false }: { register?: boolean }) {
  const [email, setEmail] = useState(''); const [password, setPassword] = useState(''); const [error, setError] = useState('')
  const navigate = useNavigate()
  async function submit(e: FormEvent) { e.preventDefault(); setError(''); try {
    await api(`/api/auth/${register ? 'register' : 'login'}`, 'POST', { email, password })
    if (register) { await api('/api/auth/login', 'POST', { email, password }) }
    navigate('/empresas')
  } catch (err) { setError((err as Error).message) } }
  return <main><h1>{register ? 'Criar conta' : 'Entrar'}</h1><form onSubmit={submit}><label>E-mail<input type="email" required maxLength={256} value={email} onChange={e => setEmail(e.target.value)} /></label><label>Senha<input type="password" required minLength={12} maxLength={128} value={password} onChange={e => setPassword(e.target.value)} /></label>{register && <p>A senha deve conter pelo menos 12 caracteres, letras maiúsculas e minúsculas, número e símbolo.</p>}{error && <p role="alert">{error}</p>}<button>{register ? 'Cadastrar' : 'Entrar'}</button></form><p><Link to={register ? '/login' : '/cadastro'}>{register ? 'Já tenho conta' : 'Criar conta'}</Link></p></main>
}
function Companies() {
  const [companies, setCompanies] = useState<Company[]>([]); const [error, setError] = useState(''); const navigate = useNavigate()
  useEffect(() => { api<Company[]>('/api/companies').then(setCompanies).catch(e => { if (e instanceof ApiError && e.status === 401) navigate('/login', { replace: true }); else setError(e.message) }) }, [navigate])
  async function logout() { try { await api('/api/auth/logout', 'POST'); navigate('/login') } catch (e) { setError((e as Error).message) } }
  return <main><header><h1>Empresas</h1><button onClick={logout}>Sair</button></header>{error && <p role="alert">{error}</p>}<p>Selecione uma empresa para continuar.</p><ul>{companies.map(c => <li key={c.id}><Link to={`/empresas/${c.id}`}>{c.name}</Link> — {c.role === 'Owner' ? 'Proprietário' : 'Administrador'}</li>)}</ul><Link to="/empresas/nova">Cadastrar empresa</Link></main>
}
function CompanyForm({ edit = false }: { edit?: boolean }) {
  const { id } = useParams(); const navigate = useNavigate(); const [name, setName] = useState(''); const [currency, setCurrency] = useState('BRL'); const [timeZone, setTimeZone] = useState('America/Sao_Paulo'); const [error, setError] = useState('')
  useEffect(() => { if (edit) api<Company>(`/api/companies/${id}`).then(c => { setName(c.name); setCurrency(c.currency); setTimeZone(c.timeZone) }).catch(e => setError(e.message)) }, [edit, id])
  async function submit(e: FormEvent) { e.preventDefault(); setError(''); try { const result = await api<Company>(edit ? `/api/companies/${id}` : '/api/companies', edit ? 'PUT' : 'POST', { name, currency, timeZone }); navigate(`/empresas/${edit ? id : result.id}`) } catch (err) { setError((err as Error).message) } }
  return <main><Link to="/empresas">← Empresas</Link><h1>{edit ? 'Configurações da empresa' : 'Cadastrar empresa'}</h1><form onSubmit={submit}><label>Nome<input required maxLength={160} value={name} onChange={e => setName(e.target.value)} /></label><label>Moeda (código de 3 letras)<input required pattern="[A-Za-z]{3}" value={currency} onChange={e => setCurrency(e.target.value)} /></label><label>Fuso horário<input required maxLength={100} value={timeZone} onChange={e => setTimeZone(e.target.value)} /></label>{error && <p role="alert">{error}</p>}<button>Salvar</button></form></main>
}
function Home() {
  const { id } = useParams(); const [company, setCompany] = useState<Company>(); const [error, setError] = useState('')
  useEffect(() => { api<Company>(`/api/companies/${id}`).then(setCompany).catch(e => setError(e.message)) }, [id])
  return <main><Link to="/empresas">← Trocar empresa</Link>{error && <p role="alert">{error}</p>}{company && <><h1>{company.name}</h1><p>Empresa ativa</p><nav aria-label="Menu da empresa"><ul className="company-menu">
    <li><Link to={`/empresas/${id}/configuracoes`}>Configurações</Link></li>
    <li><Link to={`/empresas/${id}/socios`}>Sócios</Link></li>
    <li><Link to={`/empresas/${id}/financeiro`}>Financeiro → Movimentações</Link></li>
    <li><Link to={`/empresas/${id}/cadastros/produtos`}>Produtos</Link></li>
    <li><Link to={`/empresas/${id}/cadastros/insumos`}>Insumos e embalagens</Link></li>
    <li><Link to={`/empresas/${id}/cadastros/categorias`}>Categorias</Link></li>
    <li><Link to={`/empresas/${id}/cadastros/fornecedores`}>Fornecedores</Link></li>
    <li><Link to={`/empresas/${id}/compras`}>Compras</Link></li>
    <li><Link to={`/empresas/${id}/estoque`}>Estoque</Link></li>
    <li><Link to={`/empresas/${id}/producao`}>Produção e kits</Link></li>
    <li><Link to={`/empresas/${id}/precos`}>Precificação</Link></li>
    <li><Link to={`/empresas/${id}/alertas`}>Alertas</Link></li>
  </ul></nav></>}</main>
}
export default function App() { return <BrowserRouter><Routes><Route path="/" element={<Navigate to="/empresas" replace />} /><Route path="/login" element={<Auth />} /><Route path="/cadastro" element={<Auth register />} /><Route path="/empresas" element={<Companies />} /><Route path="/empresas/nova" element={<CompanyForm />} /><Route element={<AppShell api={api} />}><Route path="/empresas/:id" element={<Home />} /><Route path="/empresas/:id/precos" element={<Pricing api={api} />} /><Route path="/empresas/:id/alertas" element={<Alerts api={api} />} /><Route path="/empresas/:id/producao" element={<Production api={api} />} /><Route path="/empresas/:id/estoque" element={<Inventory api={api} />} /><Route path="/empresas/:id/compras/:purchaseId" element={<PurchaseDrafts api={api} />} /><Route path="/empresas/:id/compras" element={<PurchaseDrafts api={api} />} /><Route path="/empresas/:id/cadastros" element={<Catalog key="products" api={api} section="products" />} /><Route path="/empresas/:id/cadastros/produtos" element={<Catalog key="products" api={api} section="products" />} /><Route path="/empresas/:id/cadastros/insumos" element={<Catalog key="supplies" api={api} section="supplies" />} /><Route path="/empresas/:id/cadastros/categorias" element={<Catalog api={api} section="categories" />} /><Route path="/empresas/:id/cadastros/fornecedores" element={<Catalog api={api} section="suppliers" />} /><Route path="/empresas/:id/financeiro" element={<Movements api={api} />} /><Route path="/empresas/:id/aplicacoes" element={<Expenditures api={api} />} /><Route path="/empresas/:id/aportes" element={<Contributions api={api} />} /><Route path="/empresas/:id/socios" element={<Partners api={api} />} /><Route path="/empresas/:id/configuracoes" element={<CompanyForm edit />} /></Route><Route path="*" element={<Navigate to="/" replace />} /></Routes></BrowserRouter> }



