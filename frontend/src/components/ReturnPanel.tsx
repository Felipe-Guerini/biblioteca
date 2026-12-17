import { useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Loan } from '../api/types'
import { useLoad } from '../api/useLoad'
import { shortDate } from '../format'
import { Panel } from './Panel'
import { Picker } from './Picker'
import { useToast } from './Toast'
import { useSend } from './useSend'

/** Devolver: procura pelo livro ou pelo nome, ou já vem escolhido da lista. */
export function ReturnPanel({ open, loanId, bookId, onClose }: {
  open: boolean
  loanId?: number
  bookId?: number
  onClose: () => void
}) {
  return (
    <Panel title="Devolver livro" open={open} onClose={onClose}>
      {open && <ReturnForm loanId={loanId} bookId={bookId} onDone={onClose} />}
    </Panel>
  )
}

function ReturnForm({ loanId, bookId, onDone }: { loanId?: number; bookId?: number; onDone: () => void }) {
  const { data: loans, error: loadError } = useLoad<Loan[]>(`/api/loans?status=open${bookId ? `&bookId=${bookId}` : ''}`)
  const [picked, setPicked] = useState<Loan | null>()
  const { sending, error, send } = useSend()
  const toast = useToast()

  // Já vem marcado quando só pode ser um.
  const suggested = loanId ? loans?.find(l => l.id === loanId) : bookId && loans?.length === 1 ? loans[0] : undefined
  const loan = picked === undefined ? suggested : picked ?? undefined

  function giveBack(event: FormEvent) {
    event.preventDefault()
    if (!loan) return
    send(
      () => api(`/api/loans/${loan.id}/return`, { method: 'POST' }),
      () => {
        onDone()
        toast('Livro devolvido', () => api(`/api/loans/${loan.id}/undo-return`, { method: 'POST' }))
      })
  }

  return (
    <form onSubmit={giveBack}>
      {(error || loadError) && <p className="bad" role="alert">{error || loadError}</p>}

      <Picker id="return-loan" label="Qual livro voltou? Procure pelo livro ou pelo nome" items={loans} chosen={loan}
        getLabel={l => l.bookTitle} getDetail={l => `Com ${l.readerName}, desde ${shortDate(l.loanedOn)}`}
        onPick={l => setPicked(l ?? null)} emptyText="Nenhum empréstimo encontrado." />

      <button className="btn solid confirm" disabled={!loan || sending}>Confirmar devolução</button>
    </form>
  )
}
