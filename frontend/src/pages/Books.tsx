import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Book } from '../api/types'
import { Panel } from '../components/Panel'
import { useToast } from '../components/Toast'

const filters = [
  { value: 'all', label: 'Todos' },
  { value: 'available', label: 'Disponíveis' },
  { value: 'out', label: 'Todos emprestados' },
]

/** Acervo: procurar, cadastrar, alterar e arquivar livros. */
export function Books() {
  const [q, setQ] = useState('')
  const [filter, setFilter] = useState('all')
  const [books, setBooks] = useState<Book[]>()
  const [error, setError] = useState('')
  const [editing, setEditing] = useState<Book | 'new'>()
  const [version, setVersion] = useState(0)
  const toast = useToast()

  useEffect(() => {
    // Se a pessoa continuar digitando, a resposta antiga é ignorada.
    let old = false
    api<Book[]>(`/api/books?${new URLSearchParams({ q, filter })}`)
      .then(found => { if (!old) { setBooks(found); setError('') } })
      .catch((failure: Error) => { if (!old) setError(failure.message) })
    return () => { old = true }
  }, [q, filter, version])

  const close = useCallback(() => setEditing(undefined), [])

  function done(message: string) {
    close()
    setVersion(v => v + 1)
    toast(message)
  }

  return <>
    <h1>Acervo</h1>
    <button type="button" className="btn solid" onClick={() => setEditing('new')}>Cadastrar livro</button>

    <label htmlFor="search">Procurar um livro</label>
    <input id="search" type="search" placeholder="Título, autor ou gênero" value={q} onChange={e => setQ(e.target.value)} />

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
          <button type="button" className="btn" aria-label={`Alterar ${book.title}`} onClick={() => setEditing(book)}>
            Alterar
          </button>
        </div>
      ))}
    </div>

    <Panel title={editing === 'new' ? 'Cadastrar livro' : 'Alterar livro'} open={!!editing} onClose={close}>
      {editing && <BookForm book={editing === 'new' ? undefined : editing} onDone={done} />}
    </Panel>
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

function BookForm({ book, onDone }: { book?: Book; onDone: (message: string) => void }) {
  const [title, setTitle] = useState(book?.title ?? '')
  const [author, setAuthor] = useState(book?.author ?? '')
  const [genre, setGenre] = useState(book?.genre ?? '')
  const [copies, setCopies] = useState(String(book?.copies ?? 1))
  const [genres, setGenres] = useState<string[]>([])
  const [confirming, setConfirming] = useState(false)
  const [error, setError] = useState('')
  const [sending, setSending] = useState(false)

  // Sugere os gêneros já usados, para não escrever o mesmo de dois jeitos.
  useEffect(() => {
    api<Book[]>('/api/books')
      .then(all => setGenres([...new Set(all.map(b => b.genre))].sort()))
      .catch(() => {})
  }, [])

  async function send(path: string, method: string, message: string, body?: unknown) {
    setSending(true)
    setError('')
    try {
      await api(path, { method, body })
      onDone(message)
    } catch (failure) {
      setError((failure as Error).message)
      setSending(false)
    }
  }

  function save(event: FormEvent) {
    event.preventDefault()
    const body = { title, author, genre, copies: Number(copies) }
    if (book) send(`/api/books/${book.id}`, 'PUT', 'Livro alterado', body)
    else send('/api/books', 'POST', 'Livro cadastrado', body)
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

      {book && !confirming && (
        <button type="button" className="btn confirm" onClick={() => setConfirming(true)}>Arquivar livro</button>
      )}
      {book && confirming && (
        <div className="found">
          <p>Arquivar “{book.title}”? Ele sai da lista.</p>
          <button type="button" className="btn solid" disabled={sending}
            onClick={() => send(`/api/books/${book.id}`, 'DELETE', 'Livro arquivado')}>
            Sim, arquivar
          </button>{' '}
          <button type="button" className="btn" onClick={() => setConfirming(false)}>Não, voltar</button>
        </div>
      )}
    </form>
  )
}
