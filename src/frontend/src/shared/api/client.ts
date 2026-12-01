export class ApiError extends Error {
  readonly status: number
  constructor(message: string, status: number) { super(message); this.status = status }
}
export type Api = <T>(path: string, method?: string, data?: unknown) => Promise<T>
export const api: Api = async <T>(path: string, method = 'GET', data?: unknown): Promise<T> => {
  const headers: Record<string, string> = {}
  if (method !== 'GET') {
    const csrf = await fetch('/api/csrf', { credentials: 'same-origin' })
    if (!csrf.ok) throw new ApiError('Não foi possível obter o token de segurança.', csrf.status)
    headers['X-CSRF-TOKEN'] = (await csrf.json()).token
    headers['Content-Type'] = 'application/json'
  }
  const response = await fetch(path, { method, headers, credentials: 'same-origin', body: data === undefined ? undefined : JSON.stringify(data) })
  if (!response.ok) {
    const body = await response.json().catch(() => ({}))
    const errors = body.errors ? Object.values(body.errors).flat().join(' ') : ''
    const fallback = response.status === 401 ? 'E-mail ou senha inválidos, ou sessão expirada.' : response.status === 403 ? 'Você não tem permissão para esta operação.' : 'Não foi possível concluir a operação.'
    throw new ApiError(response.status >= 500 ? fallback : errors || body.title || fallback, response.status)
  }
  const text = await response.text()
  return text ? JSON.parse(text) as T : undefined as T
}
