import { act, fireEvent, render, screen } from '@testing-library/react'
import { ToastProvider, useToast } from './Toast'

function Button({ undo }: { undo: () => Promise<void> }) {
  const toast = useToast()
  return <button onClick={() => toast('Livro emprestado', undo)}>emprestar</button>
}

afterEach(() => vi.useRealTimers())

it('oferece Desfazer e some depois de 8 segundos', async () => {
  vi.useFakeTimers()
  const undo = vi.fn(async () => {})
  render(<ToastProvider><Button undo={undo} /></ToastProvider>)

  fireEvent.click(screen.getByRole('button', { name: 'emprestar' }))
  await act(async () => { fireEvent.click(screen.getByRole('button', { name: 'Desfazer' })) })
  expect(undo).toHaveBeenCalledOnce()
  expect(screen.getByRole('status').textContent).toBe('Desfeito')

  act(() => vi.advanceTimersByTime(8000))
  expect(screen.getByRole('status').textContent).toBe('')
})
