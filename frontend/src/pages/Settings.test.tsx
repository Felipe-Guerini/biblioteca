import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { fakeServer } from '../testing'
import { Settings } from './Settings'

const backup = { folder: 'C:\\copias', lastBackupOn: '2026-12-07', warning: null, files: ['biblioteca-2026-12-07.db'] }
afterEach(() => vi.unstubAllGlobals())

it('só restaura depois de confirmar, citando a data', async () => {
  const fetch = fakeServer({ '/api/backup': backup })
  render(<Settings admin onLeave={() => {}} />)
  await userEvent.click(await screen.findByRole('button', { name: 'Restaurar a cópia de 07/12/2026' }))
  expect(screen.getByText(/Voltar os dados para 07\/12\/2026\?/)).toBeTruthy()
  expect(fetch.mock.calls.every(([, i]) => i.method === 'GET')).toBe(true)
  await userEvent.click(screen.getByRole('button', { name: 'Sim, restaurar' }))
  const [path, init] = fetch.mock.calls.find(([, i]) => i.method === 'POST')!
  expect([path, JSON.parse(init.body as string)]).toEqual(['/api/backup/restore', { fileName: 'biblioteca-2026-12-07.db' }])
})

const users = [
  { id: 'a', userName: 'maria', pending: false, isAdmin: true },
  { id: 'b', userName: 'ana', pending: true, isAdmin: false },
]

it('o administrador aprova um cadastro', async () => {
  const fetch = fakeServer({ '/api/backup': backup, '/api/users': users })
  render(<Settings admin onLeave={() => {}} />)
  await userEvent.click(await screen.findByRole('button', { name: 'Aprovar ana' }))
  expect(fetch.mock.calls.some(([p, i]) => i.method === 'POST' && p === '/api/users/b/approve')).toBe(true)
  expect(screen.queryByRole('button', { name: 'Remover maria' })).toBeNull()
})

it('quem não é administrador não vê usuários nem restaurar', async () => {
  const fetch = fakeServer({ '/api/backup': backup })
  render(<Settings admin={false} onLeave={() => {}} />)
  await screen.findByText('Cópia de 07/12/2026')
  expect(screen.queryByRole('heading', { name: 'Usuários' })).toBeNull()
  expect(screen.queryByRole('button', { name: /Restaurar/ })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Guardar pasta' })).toBeNull()
  expect(fetch.mock.calls.some(([p]) => p === '/api/users')).toBe(false)
})
