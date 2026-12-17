import { useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Book, Loan, Reader } from '../api/types'
import { useLoad } from '../api/useLoad'
import { dayFromToday, readerDetail } from '../format'
import { Panel } from './Panel'
import { Picker } from './Picker'
import { useToast } from './Toast'
import { useSend } from './useSend'

/** Emprestar, um passo de cada vez: livro, leitor e prazo. */
export function LendPanel({ open, bookId, onClose }: { open: boolean; bookId?: number; onClose: () => void }) {
  return (
    <Panel title="Emprestar livro" open={open} onClose={onClose}>
      {open && <LendForm bookId={bookId} onDone={onClose} />}
    </Panel>
  )
}

function LendForm({ bookId, onDone }: { bookId?: number; onDone: () => void }) {
  const { data: books, error: booksError } = useLoad<Book[]>('/api/books?filter=available')
  const { data: readers, error: readersError } = useLoad<Reader[]>('/api/readers')
  // undefined = ainda não mexeu (vale o livro que veio da lista); null = tocou em "Trocar".
  const [picked, setPicked] = useState<Book | null>()
  const [reader, setReader] = useState<Reader>()
  const [dueOn, setDueOn] = useState(() => dayFromToday(14))
  const { sending, error, send } = useSend()
  const toast = useToast()
  const book = picked === undefined ? books?.find(b => b.id === bookId) : picked ?? undefined

  function lend(event: FormEvent) {
    event.preventDefault()
    if (!book || !reader) return
    let loan: Loan
    send(
      async () => { loan = await api<Loan>('/api/loans', { method: 'POST', body: { bookId: book.id, readerId: reader.id, dueOn } }) },
      () => {
        onDone()
        toast('Livro emprestado', () => api(`/api/loans/${loan.id}`, { method: 'DELETE' }))
      })
  }

  return (
    <form onSubmit={lend}>
      {(error || booksError || readersError) && <p className="bad" role="alert">{error || booksError || readersError}</p>}

      <Picker id="lend-book" label="Qual livro?" items={books} chosen={book}
        getLabel={b => b.title} getDetail={b => `${b.author}, ${b.available} na estante`}
        onPick={b => setPicked(b ?? null)} emptyText="Nenhum livro disponível com esse nome." />

      {book && <Picker id="lend-reader" label="Quem vai levar?" items={readers} chosen={reader}
        getLabel={r => r.name} getDetail={readerDetail}
        onPick={setReader} emptyText="Leitor não encontrado. Cadastre na tela Leitores." />}

      {book && reader && <>
        <label htmlFor="due">Devolver até</label>
        <input id="due" type="date" required min={dayFromToday(0)} value={dueOn} onChange={e => setDueOn(e.target.value)} />
        <button className="btn solid confirm" disabled={sending}>Emprestar</button>
      </>}
    </form>
  )
}
