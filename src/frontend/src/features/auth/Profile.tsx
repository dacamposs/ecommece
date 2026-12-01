import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api } from '../../shared/api/client'

type Company = { id: string; name: string; otherUsers: number }
export default function Profile() {
  const navigate = useNavigate()
  const [companies, setCompanies] = useState<Company[] | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const submitting = useRef(false)
  const dialog = useRef<HTMLDialogElement>(null)
  useEffect(() => { if (confirming) dialog.current?.showModal() }, [confirming])
  async function openConfirmation() {
    setError(''); setBusy(true)
    try { setCompanies(await api<Company[]>('/api/me/deletion-preview')); setConfirming(true) }
    catch (e) { setError((e as Error).message) }
    finally { setBusy(false) }
  }
  async function remove() {
    if (submitting.current || !companies) return
    submitting.current = true; setBusy(true); setError('')
    try { await api('/api/me', 'DELETE', { companies }); navigate('/login', { replace: true }) }
    catch (e) { setError((e as Error).message); dialog.current?.close(); setConfirming(false) }
    finally { submitting.current = false; setBusy(false) }
  }
  return <main><Link to="/empresas">← Empresas</Link><h1>Meu perfil</h1><h2>Excluir conta</h2><p>A exclusão da conta é permanente.</p>
    {error && <p role="alert">{error}</p>}
    <button type="button" className="account-delete" disabled={busy} onClick={() => void openConfirmation()}>Excluir conta</button>
    {confirming && <dialog ref={dialog} aria-labelledby="delete-title" aria-describedby="delete-description" onClose={() => setConfirming(false)} onCancel={e => { if (busy) e.preventDefault() }}>
      <h2 id="delete-title">Excluir sua conta?</h2><p id="delete-description">Sua conta será excluída permanentemente. Esta ação não poderá ser desfeita.</p>
      {companies && companies.length > 0 && <><p>Você é a única pessoa proprietária das empresas abaixo. Elas e todos os seus dados serão excluídos permanentemente:</p><ul>{companies.map(c => <li key={c.id}>{c.name}{c.otherUsers > 0 && ` — ${c.otherUsers} ${c.otherUsers === 1 ? 'outra pessoa perderá' : 'outras pessoas perderão'} o acesso e não poderão recuperar os dados`}</li>)}</ul></>}
      <p>Empresas com outro proprietário permanecerão disponíveis para os demais usuários.</p>
      <div className="account-actions"><button type="button" className="button-secondary" disabled={busy} onClick={() => dialog.current?.close()}>Não, cancelar</button><button type="button" className="account-delete" disabled={busy} onClick={() => void remove()}>{busy ? 'Excluindo…' : 'Sim, excluir conta'}</button></div>
    </dialog>}
  </main>
}
