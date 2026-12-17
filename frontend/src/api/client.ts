/** Erro vindo do servidor, já com a frase para mostrar na tela. */
export class ApiFailure extends Error {
  constructor(readonly status: number, message: string) {
    super(message)
  }
}

const GENERIC = 'Algo deu errado. Tente de novo.'

export async function api<T>(path: string, init?: { method?: string; body?: unknown }): Promise<T> {
  let res: Response
  try {
    res = await fetch(path, {
      method: init?.method ?? 'GET',
      headers: init?.body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: init?.body === undefined ? undefined : JSON.stringify(init.body),
    })
  } catch {
    throw new ApiFailure(0, 'O sistema não respondeu. Feche e abra a Biblioteca.')
  }

  const data = await res.json().catch(() => null)
  if (res.ok) {
    if (init?.method && init.method !== 'GET') window.dispatchEvent(new Event('data-changed'))
    return data as T
  }

  // No login, 401 quer dizer senha errada; nas outras rotas, a sessão venceu.
  if (res.status === 401 && path !== '/api/auth/login') window.dispatchEvent(new Event('session-expired'))
  // Recusado porque a lista estava velha (já devolvido, já removido): busca de novo.
  if (init?.method && init.method !== 'GET' && (res.status === 404 || res.status === 409))
    window.dispatchEvent(new Event('data-changed'))
  throw new ApiFailure(res.status, data?.error ?? GENERIC)
}
