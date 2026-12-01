import { useRef, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import RegisterDialog from './RegisterDialog'
import { api } from '../../shared/api/client'

export default function Auth({ register = false }: { register?: boolean }) {
  const [registerOpen, setRegisterOpen] = useState(register)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const submitting = useRef(false)
  const navigate = useNavigate()
  async function submit(e: FormEvent) {
    e.preventDefault()
    if (submitting.current) return
    submitting.current = true; setBusy(true); setError('')
    try {
      await api('/api/auth/login', 'POST', { email, password })
      navigate('/empresas', { replace: true, state: { autoSelect: true } })
    } catch (err) { setError((err as Error).message) } finally { submitting.current = false; setBusy(false) }
  }
  return <div className="auth-layout">
    <section className="auth-story" aria-label="Apresentação do sistema">
      <div className="auth-brand"><span className="auth-brand-mark" aria-hidden="true">G</span><span>Gestão comercial</span></div>
      <div className="auth-story-content"><span className="auth-eyebrow">UMA VISÃO MAIS CLARA DO SEU NEGÓCIO</span><h2>Grandes negócios começam com boas decisões.</h2><p>Organize sua operação, acompanhe seus resultados e tenha mais tempo para crescer.</p><div className="auth-illustration" aria-hidden="true"><div className="illustration-heading"><span>VISÃO DO NEGÓCIO</span><span>● ● ●</span></div><div className="illustration-line"/><div className="illustration-chart"><i/><i/><i/><i/><i/><i/><i/></div><div className="illustration-footer"><span>Operação</span><span>Resultados</span><span>Estoque</span></div></div></div>
      <p className="auth-footer">Tudo o que importa, em um só lugar.</p>
    </section>
    <main className="auth-main"><div className="auth-form-wrap"><div className="auth-mobile-brand">Gestão comercial</div><span className="auth-kicker">BEM-VINDO DE VOLTA</span><h1>Acesse sua conta.</h1><p>Entre para acompanhar seu negócio.</p><form className="auth-form" onSubmit={submit}><label htmlFor="auth-email">E-mail<input id="auth-email" type="email" autoComplete="email" required maxLength={256} value={email} onChange={e => setEmail(e.target.value)} placeholder="voce@empresa.com" /></label><label htmlFor="auth-password">Senha<span className="password-control"><input id="auth-password" type={showPassword ? 'text' : 'password'} autoComplete="current-password" required minLength={12} maxLength={128} value={password} onChange={e => setPassword(e.target.value)} /><button type="button" className="password-toggle" aria-pressed={showPassword} onClick={() => setShowPassword(!showPassword)}>{showPassword ? 'Ocultar' : 'Mostrar'}</button></span></label>{error && <p className="auth-error" role="alert">{error}</p>}<button className="auth-submit" type="submit" disabled={busy}>{busy ? 'Aguarde…' : 'Acessar minha conta'} <span aria-hidden="true">→</span></button></form><p className="auth-alternative">Ainda não tem uma conta? <button type="button" className="auth-register-link" onClick={() => setRegisterOpen(true)}>Criar conta</button></p></div></main>
    {registerOpen && <RegisterDialog onClose={() => { setRegisterOpen(false); if (register) navigate('/login', { replace: true }) }} />}
  </div>
}
