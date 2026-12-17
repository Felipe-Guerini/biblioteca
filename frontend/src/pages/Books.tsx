import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Book } from '../api/types'
import { useLoad } from '../api/useLoad'
import { useSearchParams } from 'react-router-dom'
import { ArchiveButton } from '../components/ArchiveButton'
import { LendPanel } from '../components/LendPanel'
import { ReturnPanel } from '../components/ReturnPanel'
import { useSend } from '../components/useSend'
import { Panel } from '../components/Panel'
import { useToast } from '../components/Toast'

const filters = [
  { value: 'all', label: 'Todos' },
  { value: 'available', label: 'Disponíveis' },
  { value: 'out', label: 'Todos emprestados' },
]

/** Acervo: procurar, cadastrar, alterar e arquivar livros. */
export function Books() {
  const [params] = useSearchParams()
  const [q, setQ] = useState(params.get('q') ?? '')
  const [filter, setFilter] = useState('all')
  const [editing, setEditing] = useState<Book | 'new'>()
  const [lending, setLending] = useState<Book>()
  const [returning, setReturning] = useState<Book>()
  const { data: books, error } = useLoad<Book[]>(`/api/books?${new URLSearchParams({ q, filter })}`)
  const toast = useToast()

  const close = useCallback(() => setEditing(undefined), [])

  function done(message: string) {
    close()
    toast(message)
  }

  return <>
    <h1>Acervo</h1>
    <button type="button" className="btn solid" onClick={() => setEditing('new')}>Cadastrar livro</button>

    <label htmlFor="search">Procurar um livro</label>
    <input id="search" type="search" placeholder="Título, autor ou gênero" autoFocus={!!params.get('q')} value={q} onChange={e => setQ(e.target.value)} />

    <div className="filters">
      {filters.map(f => (
        <button key={f.value} type="button" aria-pressed={filter === f.value} onClick={() => setFilter(f.value)}>
          {f.label}
        </button>
      ))}
    </div>

    {error && <p className="bad" role="alert">{error}</p>}

    <div className="sheet">
      {!books && !error && <p className="empty">Carregando...</p>}
      {books?.length === 0 && <p className="empty">Nenhum livro com essa busca. Confira o nome.</p>}
      {books?.map(book => (
        <div className="row" key={book.id}>
          <div>
            <b>{book.title}</b>
            <small>{book.author}, {book.genre}</small>
          </div>
          <Shelf book={book} />
          <div className="buttons">
            {book.available > 0
              ? <button type="button" className="btn solid" aria-label={`Emprestar ${book.title}`} onClick={() => setLending(book)}>Emprestar</button>
              : <button type="button" className="btn" aria-label={`Devolver ${book.title}`} onClick={() => setReturning(book)}>Devolver</button>}
            <button type="button" className="btn" aria-label={`Alterar ${book.title}`} onClick={() => setEditing(book)}>Alterar</button>
          </div>
        </div>
      ))}
    </div>

    <Panel title={editing === 'new' ? 'Cadastrar livro' : 'Alterar livro'} open={!!editing} onClose={close}>
      {editing && <BookForm book={editing === 'new' ? undefined : editing} onDone={done} />}
    </Panel>
    <LendPanel open={!!lending} bookId={lending?.id} onClose={() => setLending(undefined)} />
    <ReturnPanel open={!!returning} bookId={returning?.id} onClose={() => setReturning(undefined)} />
  </>
}

/** Um livrinho por exemplar: cheio na estante, tracejado emprestado. */
function Shelf({ book }: { book: Book }) {
  return (
    <div>
      <div className="copies" aria-hidden="true">
        {Array.from({ length: book.copies }, (_, i) => <i key={i} className={i < book.available ? '' : 'out'} />)}
      </div>
      <small className={book.available ? '' : 'bad'}>
        {book.available ? `${book.available} de ${book.copies} na estante` : 'Todos emprestados'}
      </small>
    </div>
  )
}

export function BookForm({ book, onDone }: { book?: Book; onDone: (message: string) => void }) {
  const [title, setTitle] = useState(book?.title ?? '')
  const [author, setAuthor] = useState(book?.author ?? '')
  const [genre, setGenre] = useState(book?.genre ?? '')
  const [copies, setCopies] = useState(String(book?.copies ?? 1))
  const [genres, setGenres] = useState<string[]>([])
  const { sending, error, send } = useSend()

  // Sugere os gêneros já usados, para não escrever o mesmo de dois jeitos.
  useEffect(() => {
    api<Book[]>('/api/books')
      .then(all => setGenres([...new Set(all.map(b => b.genre))].sort()))
      .catch(() => {})
  }, [])

  const call = (path: string, method: string, message: string, body?: unknown) =>
    send(() => api(path, { method, body }), () => onDone(message))

  function save(event: FormEvent) {
    event.preventDefault()
    const body = { title, author, genre, copies: Number(copies) }
    if (book) call(`/api/books/${book.id}`, 'PUT', 'Livro alterado', body)
    else call('/api/books', 'POST', 'Livro cadastrado', body)
  }

  return (
    <form onSubmit={save}>
      {error && <p className="bad" role="alert">{error}</p>}

      <label htmlFor="title">Título</label>
      <input id="title" required maxLength={200} value={title} onChange={e => setTitle(e.target.value)} />

      <label htmlFor="author">Autor</label>
      <input id="author" required maxLength={120} value={author} onChange={e => setAuthor(e.target.value)} />

      <label htmlFor="genre">Gênero</label>
      <input id="genre" required maxLength={60} list="genres" value={genre} onChange={e => setGenre(e.target.value)} />
      <datalist id="genres">
        {genres.map(g => <option key={g} value={g} />)}
      </datalist>

      <label htmlFor="copies">Quantos exemplares?</label>
      <input id="copies" type="number" required min={1} max={999} value={copies} onChange={e => setCopies(e.target.value)} />

      <button className="btn solid confirm" disabled={sending}>{book ? 'Salvar' : 'Cadastrar'}</button>

      {book && <ArchiveButton label="Arquivar livro" name={book.title} disabled={sending}
        onConfirm={() => call(`/api/books/${book.id}`, 'DELETE', 'Livro arquivado')} />}
    </form>
  )
}
