import { useCallback, useEffect, useState } from 'react'
import { BrowserRouter, Route, Routes } from 'react-router-dom'
import { api } from './api/client'
import { Layout } from './components/Layout'
import { ToastProvider } from './components/Toast'
import { Books } from './pages/Books'
import { Home } from './pages/Home'
import { Loans } from './pages/Loans'
import { Login } from './pages/Login'
import { Readers } from './pages/Readers'
import { Settings } from './pages/Settings'

type Status = { setupNeeded: boolean; userName: string | null; isAdmin?: boolean }

function Soon({ title }: { title: string }) {
  return <>
    <h1>{title}</h1>
    <p>Esta tela chega nas próximas etapas.</p>
  </>
}

export default function App() {
  const [status, setStatus] = useState<Status>()
  const [notice, setNotice] = useState<string>()
  const [down, setDown] = useState('')

  const load = useCallback(async () => {
    try {
      setStatus(await api<Status>('/api/auth/status'))
      setDown('')
    } catch (failure) {
      setDown((failure as Error).message)
    }
  }, [])

  useEffect(() => { load() }, [load])

  useEffect(() => {
    const expired = () => {
      setNotice('Sua sessão terminou. Entre de novo.')
      setStatus({ setupNeeded: false, userName: null })
      // Depois de restaurar ou redefinir a senha, pode não haver conta: relê o que mostrar.
      api<Status>('/api/auth/status')
        .then(s => setStatus({ setupNeeded: s.setupNeeded, userName: null }))
        .catch(() => {})
    }
    window.addEventListener('session-expired', expired)
    return () => window.removeEventListener('session-expired', expired)
  }, [])

  function entered() {
    setNotice(undefined)
    load()
  }

  async function leave() {
    try {
      await api('/api/auth/logout', { method: 'POST' })
    } catch (failure) {
      return setDown((failure as Error).message)
    }
    setNotice(undefined)
    load()
  }

  if (down) return (
    <div className="auth">
      <div>
        <p className="bad" role="alert">{down}</p>
        <button type="button" className="btn solid" onClick={load}>Tentar de novo</button>
      </div>
    </div>
  )
  if (!status) return <p className="auth">Abrindo a biblioteca...</p>
  if (!status.userName) return <Login setup={status.setupNeeded} notice={notice} onEnter={entered} />

  return (
    <ToastProvider>
      <BrowserRouter>
        <Routes>
          <Route element={<Layout />}>
            <Route path="/" element={<Home />} />
            <Route path="/acervo" element={<Books />} />
            <Route path="/emprestimos" element={<Loans />} />
            <Route path="/leitores" element={<Readers />} />
            <Route path="/configuracoes" element={<Settings admin={!!status.isAdmin} onLeave={leave} />} />
            <Route path="*" element={<Soon title="Página não encontrada" />} />
          </Route>
        </Routes>
      </BrowserRouter>
    </ToastProvider>
  )
}
