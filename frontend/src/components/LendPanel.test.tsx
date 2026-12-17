import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { dayFromToday } from '../format'
import { fakeServer } from '../testing'
import { LendPanel } from './LendPanel'
import { ToastProvider } from './Toast'

const book = { id: 1, title: 'Vidas Secas', author: 'Graciliano Ramos', genre: 'Romance', copies: 2, available: 2 }
const reader = { id: 7, name: 'Ana Souza', type: 'student', className: '9º A' }
const routes = { '/api/books': [book], '/api/readers': [reader] }

const show = () => render(<ToastProvider><LendPanel open onClose={() => {}} /></ToastProvider>)
afterEach(() => vi.unstubAllGlobals())

async function choose() {
  await userEvent.click(await screen.findByRole('button', { name: /Vidas Secas/ }))
  await userEvent.click(await screen.findByRole('button', { name: /Ana Souza/ }))
}

it('mostra leitor só depois do livro, e prazo e botão só depois do leitor', async () => {
  fakeServer(routes)
  show()
  await screen.findByRole('button', { name: /Vidas Secas/ })
  expect(screen.queryByLabelText('Quem vai levar?')).toBeNull()
  await userEvent.click(screen.getByRole('button', { name: /Vidas Secas/ }))
  expect(screen.getByLabelText('Quem vai levar?')).toBeTruthy()
  expect(screen.queryByLabelText('Devolver até')).toBeNull()
  expect(screen.queryByRole('button', { name: 'Emprestar' })).toBeNull()
  await userEvent.click(await screen.findByRole('button', { name: /Ana Souza/ }))
  expect(screen.getByLabelText('Devolver até')).toBeTruthy()
  expect(screen.getByRole('button', { name: 'Emprestar' })).toBeTruthy()
})

it('sugere prazo de hoje + 14 dias', async () => {
  fakeServer(routes)
  show()
  await choose()
  expect((screen.getByLabelText('Devolver até') as HTMLInputElement).value).toBe(dayFromToday(14))
})

it('oferece "Desfazer" depois de emprestar', async () => {
  const fetch = fakeServer(routes)
  show()
  await choose()
  await userEvent.click(screen.getByRole('button', { name: 'Emprestar' }))
  expect(await screen.findByText('Livro emprestado')).toBeTruthy()
  expect(screen.getByRole('button', { name: 'Desfazer' })).toBeTruthy()
  const [, init] = fetch.mock.calls.find(([, i]) => i.method === 'POST')!
  expect(JSON.parse(init.body as string)).toEqual({ bookId: 1, readerId: 7, dueOn: dayFromToday(14) })
})
