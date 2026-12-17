import { useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { AuditEntry, Backup } from '../api/types'
import { useLoad } from '../api/useLoad'
import { useToast } from '../components/Toast'
import { useSend } from '../components/useSend'
import { shortDate } from '../format'

/** "biblioteca-2026-12-07.db" vira "Cópia de 07/12/2026"; as extras dizem quando e por quê. */
function copyName(file: string) {
  const extra = /^antes-de-(\w+)-(\d{4})-(\d\d)-(\d\d)-(\d\d)(\d\d)/.exec(file)
  if (!extra) return `Cópia de ${dayOf(file)}`
  const [, what, year, month, day, hour, minute] = extra
  const why = what === 'redefinir' ? 'redefinir a senha' : what
  return `Antes de ${why}, ${day}/${month}/${year} às ${hour}:${minute}`
}

const dayOf = (file: string) => `${shortDate(file.slice(11, 21))}/${file.slice(11, 15)}`

const actions: Record<string, string> = {
  lend: 'Emprestou',
  return: 'Recebeu de volta',
  'undo-lend': 'Desfez o empréstimo',
  'undo-return': 'Desfez a devolução',
  'archive-book': 'Arquivou o livro',
  'archive-reader': 'Arquivou o leitor',
  'approve-user': 'Aprovou o cadastro',
  'remove-user': 'Removeu a conta',
  restore: 'Restaurou a cópia',
}

/** Cópia de segurança, usuários, senha, histórico de ações e saída. */
export function Settings({ admin, onLeave }: { admin: boolean; onLeave: () => void }) {
  return <>
    <h1>Configurações</h1>
    <BackupSection admin={admin} />
    {admin && <UsersSection />}
    <PasswordSection />
    <AuditSection />
    <h2>Sair</h2>
    <button type="button" className="btn" onClick={onLeave}>Sair do sistema</button>
  </>
}

function BackupSection({ admin }: { admin: boolean }) {
  const { data, error } = useLoad<Backup>('/api/backup')
  const [folder, setFolder] = useState<string>()
  const [confirming, setConfirming] = useState<string>()
  const action = useSend()
  const toast = useToast()

  function saveFolder(event: FormEvent) {
    event.preventDefault()
    action.send(
      () => api('/api/backup/folder', { method: 'PUT', body: { folder: folder ?? data?.folder } }),
      () => toast('Pasta guardada'))
  }

  return <>
    <h2>Cópia de segurança</h2>
    <p>O sistema faz uma cópia por dia. Guarde as cópias num pendrive ou no Google Drive.</p>
    {data?.warning && <p className="warning" role="alert">{data.warning}</p>}
    {(error || action.error) && <p className="bad" role="alert">{error || action.error}</p>}
    <p className="totals">Última cópia: <b>{data?.lastBackupOn ? `${shortDate(data.lastBackupOn)}/${data.lastBackupOn.slice(0, 4)}` : 'nenhuma'}</b></p>

    <form onSubmit={saveFolder}>
      {admin && <>
      <label htmlFor="folder">Pasta das cópias (exemplo: E:\Biblioteca)</label>
      <input id="folder" value={folder ?? data?.folder ?? ''} onChange={e => setFolder(e.target.value)} />
      </>}
      <div className="buttons start">
        {admin && <button className="btn" disabled={action.sending}>Guardar pasta</button>}
        <button type="button" className="btn solid" disabled={action.sending}
          onClick={() => action.send(() => api('/api/backup', { method: 'POST' }), () => toast('Cópia feita'))}>
          Copiar agora
        </button>
      </div>
    </form>

    <div className="sheet spaced">
      {data?.files.length === 0 && <p className="empty">Nenhuma cópia nesta pasta.</p>}
      {data?.files.map(file => (
        <div className="row" key={file}>
          <b>{copyName(file)}</b>
          {confirming === file
            ? <span>{file.startsWith('antes') ? 'Voltar os dados para esse momento?' : `Voltar os dados para ${dayOf(file)}?`} O que foi feito depois sai do sistema. Contas e senhas continuam as de hoje.</span>
            : <span />}
          {confirming === file
            ? <div className="buttons">
              <button type="button" className="btn solid" disabled={action.sending}
                onClick={() => action.send(
                  () => api('/api/backup/restore', { method: 'POST', body: { fileName: file } }),
                  () => { setConfirming(undefined); toast('Dados restaurados') })}>
                Sim, restaurar
              </button>
              <button type="button" className="btn" onClick={() => setConfirming(undefined)}>Não, voltar</button>
            </div>
            : admin && <button type="button" className="btn" aria-label={`Restaurar: ${copyName(file)}`} onClick={() => setConfirming(file)}>
              Restaurar
            </button>}
        </div>
      ))}
    </div>
  </>
}

type Account = { id: string; userName: string; pending: boolean; isAdmin: boolean }

function UsersSection() {
  const { data, error } = useLoad<Account[]>('/api/users')
  const [removing, setRemoving] = useState<string>()
  const action = useSend()
  const toast = useToast()

  return <>
    <h2>Usuários</h2>
    <p>Quem se cadastra só entra depois que você aprovar. Aprove apenas quem você conhece.</p>
    {(error || action.error) && <p className="bad" role="alert">{error || action.error}</p>}
    <div className="sheet">
      {data?.map(user => (
        <div className="row" key={user.id}>
          <b>{user.userName}</b>
          <span>{user.isAdmin ? 'Administrador' : user.pending ? 'Esperando aprovação' : 'Pode entrar'}</span>
          {user.isAdmin ? <span /> : removing === user.id
            ? <div className="buttons">
              <button type="button" className="btn solid" disabled={action.sending}
                onClick={() => action.send(
                  () => api(`/api/users/${user.id}`, { method: 'DELETE' }),
                  () => { setRemoving(undefined); toast('Conta removida') })}>
                Sim, remover {user.userName}
              </button>
              <button type="button" className="btn" onClick={() => setRemoving(undefined)}>Não, voltar</button>
            </div>
            : <div className="buttons">
              {user.pending && <button type="button" className="btn solid" disabled={action.sending}
                aria-label={`Aprovar ${user.userName}`}
                onClick={() => action.send(
                  () => api(`/api/users/${user.id}/approve`, { method: 'POST' }),
                  () => toast('Cadastro aprovado'))}>
                Aprovar
              </button>}
              <button type="button" className="btn" aria-label={`Remover ${user.userName}`} onClick={() => setRemoving(user.id)}>
                Remover
              </button>
            </div>}
        </div>
      ))}
    </div>
  </>
}

function PasswordSection() {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')
  const [mismatch, setMismatch] = useState('')
  const { sending, error, send } = useSend()
  const toast = useToast()

  function change(event: FormEvent) {
    event.preventDefault()
    if (next !== repeat) return setMismatch('As duas senhas novas estão diferentes. Digite de novo.')
    setMismatch('')
    send(
      () => api('/api/auth/password', { method: 'POST', body: { current, next } }),
      () => { setCurrent(''); setNext(''); setRepeat(''); toast('Senha trocada') })
  }

  return <>
    <h2>Trocar a senha</h2>
    <form onSubmit={change}>
      {(mismatch || error) && <p className="bad" role="alert">{mismatch || error}</p>}
      <label htmlFor="current">Senha atual</label>
      <input id="current" type="password" required autoComplete="current-password" value={current} onChange={e => setCurrent(e.target.value)} />
      <label htmlFor="next">Senha nova (pelo menos 6 letras ou números)</label>
      <input id="next" type="password" required minLength={6} autoComplete="new-password" value={next} onChange={e => setNext(e.target.value)} />
      <label htmlFor="repeat-next">Repita a senha nova</label>
      <input id="repeat-next" type="password" required autoComplete="new-password" value={repeat} onChange={e => setRepeat(e.target.value)} />
      <button className="btn" disabled={sending}>Trocar a senha</button>
    </form>
  </>
}

function AuditSection() {
  const { data, error } = useLoad<AuditEntry[]>('/api/audit?limit=100')

  return <>
    <h2>Histórico de ações</h2>
    {error && <p className="bad" role="alert">{error}</p>}
    <div className="sheet">
      {data?.length === 0 && <p className="empty">Nada registrado ainda.</p>}
      {data?.map(entry => (
        <div className="row" key={entry.id}>
          <div><b>{actions[entry.action] ?? entry.action}</b><small>{entry.detail}</small></div>
          <div>{entry.user}<small>{new Date(entry.at).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })}</small></div>
          <span />
        </div>
      ))}
    </div>
  </>
}
