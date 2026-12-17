import { useState, type FormEvent } from 'react'
import { api } from '../api/client'

/** Entrada e cadastro. No primeiro uso, cria o administrador. */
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
  const [registering, setRegistering] = useState(false)
  const [done, setDone] = useState('')
  const creating = setup || registering

  function change(register: boolean) {
    setRegistering(register)
    setPassword('')
    setRepeat('')
    setError('')
    setDone('')
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (creating && password !== repeat) return setError('As duas senhas estão diferentes. Digite de novo.')

    setSending(true)
    setDone('')
    setError('')
    try {
      const route = setup ? 'setup' : registering ? 'register' : 'login'
      await api(`/api/auth/${route}`, { method: 'POST', body: { userName, password } })
      if (!registering) onEnter()
      else {
        change(false)
        setDone('Cadastro feito. Agora o administrador precisa aprovar.')
      }
      setSending(false)
    } catch (failure) {
      setError((failure as Error).message)
      setSending(false)
    }
  }

  const message = error || (done ? '' : notice)

  return (
    <div className="auth">
      <form onSubmit={submit}>
        <p className="brand">Biblioteca</p>
        <h1>{setup ? 'Criar administrador' : registering ? 'Cadastre-se' : 'Entrar'}</h1>
        {setup && <p>Este é o primeiro uso. Escolha um nome e uma senha para quem cuida da biblioteca.</p>}
        {registering && <p>Depois do cadastro, o administrador precisa aprovar para você entrar.</p>}
        {done && <p role="status">{done}</p>}
        {message && <p className="bad" role="alert">{message}</p>}

        <label htmlFor="user">Seu nome de usuário</label>
        <input id="user" autoComplete="username" required value={userName} onChange={e => setUserName(e.target.value)} />

        <label htmlFor="password">Senha</label>
        <input id="password" type="password" required minLength={creating ? 6 : undefined}
          autoComplete={creating ? 'new-password' : 'current-password'}
          value={password} onChange={e => setPassword(e.target.value)} />

        {creating && <>
          <label htmlFor="repeat">Repita a senha</label>
          <input id="repeat" type="password" required autoComplete="new-password"
            value={repeat} onChange={e => setRepeat(e.target.value)} />
        </>}

        <button className="btn solid confirm" disabled={sending}>
          {setup ? 'Criar e entrar' : registering ? 'Cadastrar' : 'Entrar'}
        </button>
        {!setup && (
          <button type="button" className="btn confirm" onClick={() => change(!registering)}>
            {registering ? 'Já tenho cadastro' : 'Cadastre-se'}
          </button>
        )}
      </form>
    </div>
  )
}
