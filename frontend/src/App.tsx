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

type Status = { setupNeeded: boolean; userName: string | null }

function Soon({ title }: { title: string }) {
  return <>
    <h1>{title}</h1>
    <p>Esta tela chega nas próximas etapas.</p>
  </>
}

export default function App() {
  const [status, setStatus] = useState<Status>()
  const [notice, setNotice] = useState<string>()

  const load = useCallback(async () => {
    try {
      setStatus(await api<Status>('/api/auth/status'))
    } catch (failure) {
      setNotice((failure as Error).message)
      setStatus({ setupNeeded: false, userName: null })
    }
  }, [])

  useEffect(() => { load() }, [load])

  useEffect(() => {
    const expired = () => {
      setNotice('Sua sessão terminou. Entre de novo.')
      setStatus({ setupNeeded: false, userName: null })
    }
    window.addEventListener('session-expired', expired)
    return () => window.removeEventListener('session-expired', expired)
  }, [])

  function entered() {
    setNotice(undefined)
    load()
  }

  async function leave() {
    await api('/api/auth/logout', { method: 'POST' })
    setNotice(undefined)
    load()
  }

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
            <Route path="/configuracoes" element={
              <>
                <Soon title="Configurações" />
                <button type="button" className="btn" onClick={leave}>Sair do sistema</button>
              </>
            } />
            <Route path="*" element={<Soon title="Página não encontrada" />} />
          </Route>
        </Routes>
      </BrowserRouter>
    </ToastProvider>
  )
}
