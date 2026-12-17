import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { fakeServer } from '../testing'
import { Settings } from './Settings'

const backup = { folder: 'C:\\copias', lastBackupOn: '2026-12-07', warning: null, files: ['biblioteca-2026-12-07.db'] }
afterEach(() => vi.unstubAllGlobals())

it('só restaura depois de confirmar, citando a data', async () => {
  const fetch = fakeServer({ '/api/backup': backup })
  render(<Settings onLeave={() => {}} />)
  await userEvent.click(await screen.findByRole('button', { name: 'Restaurar a cópia de 07/12/2026' }))
  expect(screen.getByText(/Voltar os dados para 07\/12\/2026\?/)).toBeTruthy()
  expect(fetch.mock.calls.every(([, i]) => i.method === 'GET')).toBe(true)
  await userEvent.click(screen.getByRole('button', { name: 'Sim, restaurar' }))
  const [path, init] = fetch.mock.calls.find(([, i]) => i.method === 'POST')!
  expect([path, JSON.parse(init.body as string)]).toEqual(['/api/backup/restore', { fileName: 'biblioteca-2026-12-07.db' }])
})
