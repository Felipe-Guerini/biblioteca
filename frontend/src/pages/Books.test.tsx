import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { ToastProvider } from '../components/Toast'
import { Books } from './Books'

const casmurro = { id: 1, title: 'Dom Casmurro', author: 'Machado de Assis', genre: 'Romance', copies: 3, available: 2 }

/** Servidor de mentira que guarda os pedidos recebidos. */
function fakeServer(books: unknown[]) {
  const fetch = vi.fn(async (_path: string, init: RequestInit) =>
    new Response(JSON.stringify(init.method === 'GET' ? books : {}), { status: 200 }))
  vi.stubGlobal('fetch', fetch)
  return fetch
}

const show = () => render(<MemoryRouter><ToastProvider><Books /></ToastProvider></MemoryRouter>)

// O jsdom não abre <dialog> sozinho.
beforeAll(() => {
  HTMLDialogElement.prototype.showModal = function () { this.open = true }
  HTMLDialogElement.prototype.close = function () { this.open = false; this.dispatchEvent(new Event('close')) }
})
afterEach(() => vi.unstubAllGlobals())

it('mostra "2 de 3 na estante" e um livrinho por exemplar', async () => {
  fakeServer([casmurro])
  const { container } = show()
  expect(await screen.findByText('2 de 3 na estante')).toBeTruthy()
  expect(container.querySelectorAll('.copies i')).toHaveLength(3)
  expect(container.querySelectorAll('.copies i.out')).toHaveLength(1)
})

it('mostra "Nenhum livro com essa busca. Confira o nome." quando vazio', async () => {
  fakeServer([])
  show()
  expect(await screen.findByText('Nenhum livro com essa busca. Confira o nome.')).toBeTruthy()
})

it('envia a busca e o filtro para o servidor', async () => {
  const fetch = fakeServer([casmurro])
  show()
  await userEvent.type(screen.getByLabelText('Procurar um livro'), 'dom')
  await userEvent.click(screen.getByRole('button', { name: 'Disponíveis' }))
  expect(fetch.mock.lastCall![0]).toBe('/api/books?q=dom&filter=available')
})

it('cadastra pelo painel e avisa "Livro cadastrado"', async () => {
  const fetch = fakeServer([])
  show()
  await userEvent.click(screen.getByRole('button', { name: 'Cadastrar livro' }))
  await userEvent.type(screen.getByLabelText('Título'), 'Vidas Secas')
  await userEvent.type(screen.getByLabelText('Autor'), 'Graciliano Ramos')
  await userEvent.type(screen.getByLabelText('Gênero'), 'Romance')
  await userEvent.click(screen.getByRole('button', { name: 'Cadastrar' }))

  expect(await screen.findByText('Livro cadastrado')).toBeTruthy()
  const [path, init] = fetch.mock.calls.find(([, i]) => i.method === 'POST')!
  expect(path).toBe('/api/books')
  expect(JSON.parse(init.body as string))
    .toEqual({ title: 'Vidas Secas', author: 'Graciliano Ramos', genre: 'Romance', copies: 1 })
})

it('só arquiva depois de confirmar, citando o título', async () => {
  const fetch = fakeServer([casmurro])
  show()
  await userEvent.click(await screen.findByRole('button', { name: 'Alterar Dom Casmurro' }))
  const panel = within(screen.getByRole('dialog', { name: 'Alterar livro' }))
  await userEvent.click(panel.getByRole('button', { name: 'Arquivar livro' }))
  expect(panel.getByText('Arquivar “Dom Casmurro”? Ele sai da lista.')).toBeTruthy()
  expect(fetch.mock.calls.every(([, i]) => i.method === 'GET')).toBe(true)

  await userEvent.click(panel.getByRole('button', { name: 'Sim, arquivar' }))
  expect(await screen.findByText('Livro arquivado')).toBeTruthy()
  expect(fetch.mock.calls.some(([p, i]) => p === '/api/books/1' && i.method === 'DELETE')).toBe(true)
})

it('mostra o título com <script> como texto, sem executar', async () => {
  fakeServer([{ ...casmurro, title: '<script>alert(1)</script>' }])
  const { container } = show()
  expect(await screen.findByText('<script>alert(1)</script>')).toBeTruthy()
  expect(container.querySelector('script')).toBeNull()
})
