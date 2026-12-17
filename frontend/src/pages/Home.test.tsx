import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { fakeServer } from '../testing'
import { Books } from './Books'
import { Home } from './Home'

const summary = { titles: 1, copies: 2, available: 2, loaned: 0, late: [] }
const routes = { '/api/summary': summary, '/api/backup': { warning: null } }

const show = () => render(
  <MemoryRouter>
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/acervo" element={<Books />} />
    </Routes>
  </MemoryRouter>)
afterEach(() => vi.unstubAllGlobals())

it('mostra os três botões Emprestar livro, Devolver livro, Cadastrar livro', () => {
  fakeServer(routes)
  show()
  for (const name of ['Emprestar livro', 'Devolver livro', 'Cadastrar livro'])
    expect(screen.getByRole('button', { name })).toBeTruthy()
})

it('mostra "Nenhum livro atrasado." sem atrasos', async () => {
  fakeServer(routes)
  show()
  expect(await screen.findByText('Nenhum livro atrasado.')).toBeTruthy()
})

it('digitar na busca leva ao Acervo já filtrado', async () => {
  const fetch = fakeServer(routes)
  show()
  await userEvent.type(screen.getByLabelText('Procurar um livro'), 'dom')
  expect(screen.getByRole('heading', { name: 'Acervo' })).toBeTruthy()
  expect((screen.getByLabelText('Procurar um livro') as HTMLInputElement).value).toBe('dom')
  expect(fetch.mock.calls.some(([path]) => path === '/api/books?q=dom&filter=all')).toBe(true)
})
