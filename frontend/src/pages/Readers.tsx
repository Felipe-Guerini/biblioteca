import { useCallback, useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Reader, ReaderType } from '../api/types'
import { useLoad } from '../api/useLoad'
import { ArchiveButton } from '../components/ArchiveButton'
import { Panel } from '../components/Panel'
import { useToast } from '../components/Toast'
import { useSend } from '../components/useSend'
import { readerDetail } from '../format'

/** Leitores: procurar, cadastrar, alterar e arquivar. */
export function Readers() {
  const [q, setQ] = useState('')
  const [editing, setEditing] = useState<Reader | 'new'>()
  const { data: readers, error } = useLoad<Reader[]>(`/api/readers?${new URLSearchParams({ q })}`)
  const toast = useToast()
  const close = useCallback(() => setEditing(undefined), [])

  function done(message: string) {
    close()
    toast(message)
  }

  return <>
    <h1>Leitores</h1>
    <button type="button" className="btn solid" onClick={() => setEditing('new')}>Cadastrar leitor</button>

    <label htmlFor="search">Procurar um leitor</label>
    <input id="search" type="search" placeholder="Nome" value={q} onChange={e => setQ(e.target.value)} />

    {error && <p className="bad" role="alert">{error}</p>}

    <div className="sheet spaced">
      {!readers && !error && <p className="empty">Carregando...</p>}
      {readers?.length === 0 && <p className="empty">Nenhum leitor encontrado.</p>}
      {readers?.map(reader => (
        <div className="row" key={reader.id}>
          <div><b>{reader.name}</b></div>
          <div>{readerDetail(reader)}</div>
          <button type="button" className="btn" aria-label={`Alterar ${reader.name}`} onClick={() => setEditing(reader)}>
            Alterar
          </button>
        </div>
      ))}
    </div>

    <Panel title={editing === 'new' ? 'Cadastrar leitor' : 'Alterar leitor'} open={!!editing} onClose={close}>
      {editing && <ReaderForm reader={editing === 'new' ? undefined : editing} onDone={done} />}
    </Panel>
  </>
}

function ReaderForm({ reader, onDone }: { reader?: Reader; onDone: (message: string) => void }) {
  const [name, setName] = useState(reader?.name ?? '')
  const [type, setType] = useState<ReaderType>(reader?.type ?? 'student')
  const [className, setClassName] = useState(reader?.className ?? '')
  const { sending, error, send } = useSend()

  function save(event: FormEvent) {
    event.preventDefault()
    const body = { name, type, className: type === 'student' ? className : null }
    send(
      () => api(reader ? `/api/readers/${reader.id}` : '/api/readers', { method: reader ? 'PUT' : 'POST', body }),
      () => onDone(reader ? 'Leitor alterado' : 'Leitor cadastrado'))
  }

  return (
    <form onSubmit={save}>
      {error && <p className="bad" role="alert">{error}</p>}

      <label htmlFor="name">Nome</label>
      <input id="name" required maxLength={120} value={name} onChange={e => setName(e.target.value)} />

      <label htmlFor="type">Quem é?</label>
      <select id="type" value={type} onChange={e => setType(e.target.value as ReaderType)}>
        <option value="student">Aluno</option>
        <option value="teacher">Professor</option>
        <option value="staff">Funcionário</option>
      </select>

      {type === 'student' && <>
        <label htmlFor="class">Turma</label>
        <input id="class" required maxLength={30} value={className} onChange={e => setClassName(e.target.value)} />
      </>}

      <button className="btn solid confirm" disabled={sending}>{reader ? 'Salvar' : 'Cadastrar'}</button>

      {reader && <ArchiveButton label="Arquivar leitor" name={reader.name} disabled={sending}
        onConfirm={() => send(() => api(`/api/readers/${reader.id}`, { method: 'DELETE' }), () => onDone('Leitor arquivado'))} />}
    </form>
  )
}
