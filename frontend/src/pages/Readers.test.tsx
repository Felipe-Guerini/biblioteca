import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ToastProvider } from '../components/Toast'
import { fakeServer } from '../testing'
import { Readers } from './Readers'

const show = () => render(<ToastProvider><Readers /></ToastProvider>)
afterEach(() => vi.unstubAllGlobals())

it('esconde o campo turma para professor e funcionário', async () => {
  fakeServer({ '/api/readers': [] })
  show()
  await userEvent.click(screen.getByRole('button', { name: 'Cadastrar leitor' }))
  expect(screen.getByLabelText('Turma')).toBeTruthy()
  await userEvent.selectOptions(screen.getByLabelText('Quem é?'), 'teacher')
  expect(screen.queryByLabelText('Turma')).toBeNull()
  await userEvent.selectOptions(screen.getByLabelText('Quem é?'), 'staff')
  expect(screen.queryByLabelText('Turma')).toBeNull()
})

it('cadastra e avisa "Leitor cadastrado"', async () => {
  const fetch = fakeServer({ '/api/readers': [] })
  show()
  await userEvent.click(screen.getByRole('button', { name: 'Cadastrar leitor' }))
  await userEvent.type(screen.getByLabelText('Nome'), 'Ana Souza')
  await userEvent.type(screen.getByLabelText('Turma'), '9º A')
  await userEvent.click(screen.getByRole('button', { name: 'Cadastrar' }))
  expect(await screen.findByText('Leitor cadastrado')).toBeTruthy()
  const [, init] = fetch.mock.calls.find(([, i]) => i.method === 'POST')!
  expect(JSON.parse(init.body as string)).toEqual({ name: 'Ana Souza', type: 'student', className: '9º A' })
})
