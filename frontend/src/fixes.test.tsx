import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { api } from './api/client'
import App from './App'
import { LendPanel } from './components/LendPanel'
import { Settings } from './pages/Settings'
import { fakeServer } from './testing'

function server(routes: Record<string, [number, unknown]>) {
  const fetch = vi.fn(async (path: string, _init?: RequestInit) => {
    const [status, body] = routes[path] ?? [200, []]
    return new Response(JSON.stringify(body), { status })
  })
  vi.stubGlobal('fetch', fetch)
  return fetch
}
afterEach(() => vi.unstubAllGlobals())

const logged = { setupNeeded: false, userName: 'maria', isAdmin: true }
const backup = { folder: 'C:\\copias', lastBackupOn: null, warning: null, files: ['antes-de-restaurar-2026-12-07-143000.db'] }

it('depois de perder a sessão, mostra o primeiro uso se não houver mais contas', async () => {
  const routes: Record<string, [number, unknown]> = { '/api/auth/status': [200, logged], '/api/books': [401, {}] }
  server(routes)
  render(<App />)
  await screen.findByRole('link', { name: 'Acervo' })
  routes['/api/auth/status'] = [200, { setupNeeded: true, userName: null }]
  await api('/api/books').catch(() => {})
  expect(await screen.findByRole('heading', { name: 'Criar administrador' })).toBeTruthy()
})

it('se o sistema não responder ao abrir, oferece tentar de novo', async () => {
  const routes: Record<string, [number, unknown]> = { '/api/auth/status': [500, {}] }
  server(routes)
  render(<App />)
  const again = await screen.findByRole('button', { name: 'Tentar de novo' })
  routes['/api/auth/status'] = [200, { setupNeeded: true, userName: null }]
  await userEvent.click(again)
  expect(await screen.findByRole('heading', { name: 'Criar administrador' })).toBeTruthy()
})

it('mostra o erro ao emprestar quando a lista não carrega', async () => {
  server({ '/api/books?filter=available': [500, { error: 'O sistema falhou.' }] })
  render(<LendPanel open onClose={() => {}} />)
  expect((await screen.findByRole('alert')).textContent).toBe('O sistema falhou.')
})

it('não troca a senha quando as duas novas são diferentes', async () => {
  const fetch = fakeServer({ '/api/backup': backup })
  render(<Settings admin onLeave={() => {}} />)
  await userEvent.type(screen.getByLabelText('Senha atual'), 'segredo1')
  await userEvent.type(screen.getByLabelText(/Senha nova/), 'segredo2')
  await userEvent.type(screen.getByLabelText('Repita a senha nova'), 'segredo3')
  await userEvent.click(screen.getByRole('button', { name: 'Trocar a senha' }))
  expect(screen.getByRole('alert').textContent).toBe('As duas senhas novas estão diferentes. Digite de novo.')
  expect(fetch.mock.calls.every(([, i]) => i.method === 'GET')).toBe(true)
})

it('mostra a cópia feita antes de uma restauração', async () => {
  fakeServer({ '/api/backup': backup })
  render(<Settings admin onLeave={() => {}} />)
  expect(await screen.findByText('Antes de restaurar, 07/12/2026 às 14:30')).toBeTruthy()
})

it('busca os dados de novo quando a pessoa volta para a tela', async () => {
  const fetch = fakeServer({ '/api/backup': backup })
  render(<Settings admin onLeave={() => {}} />)
  await screen.findByRole('heading', { name: 'Usuários' })
  const before = fetch.mock.calls.length
  window.dispatchEvent(new Event('focus'))
  await vi.waitFor(() => expect(fetch.mock.calls.length).toBeGreaterThan(before))
})
