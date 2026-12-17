import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { api } from './api/client'
import App from './App'

/** Servidor de mentira: cada rota responde o que o teste mandar. */
function fakeServer(routes: Record<string, [number, unknown]>) {
  vi.stubGlobal('fetch', vi.fn(async (path: string) => {
    const [status, body] = routes[path] ?? [404, { error: 'rota não simulada' }]
    return new Response(JSON.stringify(body), { status })
  }))
}

const loggedOut = { setupNeeded: false, userName: null }
afterEach(() => vi.unstubAllGlobals())

it('mostra "Criar administrador" no primeiro uso', async () => {
  fakeServer({ '/api/auth/status': [200, { setupNeeded: true, userName: null }] })
  render(<App />)
  expect(await screen.findByRole('heading', { name: 'Criar administrador' })).toBeTruthy()
})

it('avisa quando as duas senhas do primeiro uso são diferentes', async () => {
  fakeServer({ '/api/auth/status': [200, { setupNeeded: true, userName: null }] })
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Seu nome de usuário'), 'maria')
  await userEvent.type(screen.getByLabelText('Senha'), 'segredo1')
  await userEvent.type(screen.getByLabelText('Repita a senha'), 'segredo2')
  await userEvent.click(screen.getByRole('button', { name: 'Criar e entrar' }))
  expect(screen.getByRole('alert').textContent).toBe('As duas senhas estão diferentes. Digite de novo.')
})

it('mostra o erro do servidor quando a senha está errada', async () => {
  fakeServer({
    '/api/auth/status': [200, loggedOut],
    '/api/auth/login': [401, { error: 'Usuário ou senha incorretos.' }],
  })
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Seu nome de usuário'), 'maria')
  await userEvent.type(screen.getByLabelText('Senha'), 'errada1')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
  expect((await screen.findByRole('alert')).textContent).toBe('Usuário ou senha incorretos.')
})

it('volta ao login com aviso quando a API responde 401', async () => {
  fakeServer({
    '/api/auth/status': [200, { setupNeeded: false, userName: 'maria' }],
    '/api/books': [401, {}],
  })
  render(<App />)
  await screen.findByRole('link', { name: 'Acervo' })
  await api('/api/books').catch(() => {})
  expect(await screen.findByText('Sua sessão terminou. Entre de novo.')).toBeTruthy()
})

it('cadastra outra pessoa e avisa que falta a aprovação', async () => {
  fakeServer({ '/api/auth/status': [200, loggedOut], '/api/auth/register': [200, null] })
  render(<App />)
  await userEvent.click(await screen.findByRole('button', { name: 'Cadastre-se' }))
  await userEvent.type(screen.getByLabelText('Seu nome de usuário'), 'ana')
  await userEvent.type(screen.getByLabelText('Senha'), 'segredo2')
  await userEvent.type(screen.getByLabelText('Repita a senha'), 'segredo2')
  await userEvent.click(screen.getByRole('button', { name: 'Cadastrar' }))
  expect((await screen.findByRole('status')).textContent).toBe('Cadastro feito. Agora o administrador precisa aprovar.')
  expect(screen.getByRole('heading', { name: 'Entrar' })).toBeTruthy()
  await userEvent.type(screen.getByLabelText('Senha'), 'segredo2')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
  expect(screen.queryByText(/Cadastro feito/)).toBeNull()
})
