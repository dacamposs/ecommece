import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { api } from '../../shared/api/client'
import { PhoneInput } from '../../shared/inputs/PhoneInput'
import { passwordRules } from './passwordRules'

export default function RegisterDialog({ onClose }: { onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const sending = useRef(false)
  const fieldId = useId()
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [emailInvalid, setEmailInvalid] = useState(false)
  const [emailTouched, setEmailTouched] = useState(false)
  const [phone, setPhone] = useState('')
  const [password, setPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const navigate = useNavigate()
  const rules = passwordRules(password, confirmation)
  useEffect(() => { dialog.current?.showModal() }, [])
  async function submit(event: FormEvent) {
    event.preventDefault()
    if (sending.current) return
    if (!rules.every(rule => rule.met)) { setError('Confira os requisitos de senha.'); return }
    sending.current = true; setBusy(true); setError('')
    try {
      await api('/api/auth/register', 'POST', { name, email, phone, password, confirmPassword: confirmation })
      await api('/api/auth/login', 'POST', { email, password })
      navigate('/empresas', { replace: true, state: { autoSelect: true } })
    } catch (err) { setError((err as Error).message) }
    finally { sending.current = false; setBusy(false) }
  }
  return <dialog ref={dialog} className="registration-dialog" aria-labelledby="registration-title" onClose={onClose} onCancel={e => { if (busy) e.preventDefault() }}>
    <h2 id="registration-title">Criar conta</h2><p>Preencha seus dados para começar.</p>
    <form className="auth-form" onSubmit={submit} autoComplete="off">
      <label htmlFor={`${fieldId}-name`}>Nome<input id={`${fieldId}-name`} autoComplete="off" required maxLength={160} value={name} onChange={e => setName(e.target.value)} /></label>
      <label htmlFor={`${fieldId}-email`}>E-mail<input id={`${fieldId}-email`} type="email" autoComplete="off" required maxLength={256} value={email} aria-invalid={emailTouched && emailInvalid || undefined} aria-describedby={emailTouched && emailInvalid ? `${fieldId}-email-error` : undefined} onChange={e => { setEmail(e.target.value); if (emailTouched) setEmailInvalid(!e.target.validity.valid) }} onBlur={e => { setEmailTouched(true); setEmailInvalid(!e.target.validity.valid) }} onInvalid={() => { setEmailTouched(true); setEmailInvalid(true) }} />{emailTouched && emailInvalid && <span id={`${fieldId}-email-error`} role="alert">Informe um e-mail válido.</span>}</label>
      <label htmlFor={`${fieldId}-phone`}>Telefone celular<PhoneInput id={`${fieldId}-phone`} autoComplete="off" required maxLength={32} value={phone} onValueChange={setPhone} /></label>
      <label htmlFor={`${fieldId}-password`}>Senha<input id={`${fieldId}-password`} aria-describedby={`${fieldId}-password-rules`} type="password" autoComplete="new-password" required minLength={12} maxLength={128} value={password} onChange={e => setPassword(e.target.value)} /></label>
      <label htmlFor={`${fieldId}-confirmation`}>Confirmação de senha<input id={`${fieldId}-confirmation`} aria-describedby={`${fieldId}-password-rules`} type="password" autoComplete="new-password" required minLength={12} maxLength={128} value={confirmation} onChange={e => setConfirmation(e.target.value)} /></label>
      <ul id={`${fieldId}-password-rules`} className="password-rules" aria-label="Requisitos da senha">
        {rules.map(rule => <li key={rule.label} className={rule.met ? 'met' : undefined}><span aria-hidden="true" className="password-rule-icon">{rule.met ? '\u2713' : '\u25cb'}</span><span>{rule.label}</span><span className="visually-hidden">{rule.met ? ' - atendido' : ' - pendente'}</span></li>)}
      </ul>
      {error && <p className="auth-error" role="alert">{error}</p>}
      <div className="account-actions"><button type="button" className="button-secondary" disabled={busy} onClick={() => dialog.current?.close()}>Cancelar</button><button type="submit" disabled={busy}>{busy ? 'Aguarde…' : 'Criar minha conta'}</button></div>
    </form>
  </dialog>
}
