import { useState, type FormEvent } from 'react'
import { api } from '../api/client'

/** Entrada do sistema. No primeiro uso, cria o administrador. */
export function Login({ setup, notice, onEnter }: {
  setup: boolean
  notice?: string
  onEnter: () => void
}) {
  const [userName, setUserName] = useState('')
  const [password, setPassword] = useState('')
  const [repeat, setRepeat] = useState('')
  const [error, setError] = useState('')
  const [sending, setSending] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (setup && password !== repeat) return setError('As duas senhas estão diferentes. Digite de novo.')

    setSending(true)
    setError('')
    try {
      await api(setup ? '/api/auth/setup' : '/api/auth/login', { method: 'POST', body: { userName, password } })
      onEnter()
    } catch (failure) {
      setError((failure as Error).message)
      setSending(false)
    }
  }

  const message = error || notice

  return (
    <div className="auth">
      <form onSubmit={submit}>
        <p className="brand">Biblioteca</p>
        <h1>{setup ? 'Criar administrador' : 'Entrar'}</h1>
        {setup && <p>Este é o primeiro uso. Escolha um nome e uma senha para quem cuida da biblioteca.</p>}
        {message && <p className="bad" role="alert">{message}</p>}

        <label htmlFor="user">Seu nome de usuário</label>
        <input id="user" autoComplete="username" required value={userName} onChange={e => setUserName(e.target.value)} />

        <label htmlFor="password">Senha</label>
        <input id="password" type="password" required minLength={setup ? 6 : undefined}
          autoComplete={setup ? 'new-password' : 'current-password'}
          value={password} onChange={e => setPassword(e.target.value)} />

        {setup && <>
          <label htmlFor="repeat">Repita a senha</label>
          <input id="repeat" type="password" required autoComplete="new-password"
            value={repeat} onChange={e => setRepeat(e.target.value)} />
        </>}

        <button className="btn solid confirm" disabled={sending}>
          {setup ? 'Criar e entrar' : 'Entrar'}
        </button>
      </form>
    </div>
  )
}
