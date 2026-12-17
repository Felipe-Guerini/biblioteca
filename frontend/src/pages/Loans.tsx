import { useState } from 'react'
import type { Loan } from '../api/types'
import { useLoad } from '../api/useLoad'
import { LoanRow } from '../components/LoanRow'
import { ReturnPanel } from '../components/ReturnPanel'

/** Empréstimos em aberto (atrasados primeiro, pois o prazo é o mais antigo) e o histórico. */
export function Loans() {
  const open = useLoad<Loan[]>('/api/loans?status=open')
  const returned = useLoad<Loan[]>('/api/loans?status=returned')
  const [returning, setReturning] = useState<Loan>()

  return <>
    <h1>Empréstimos</h1>
    {(open.error || returned.error) && <p className="bad" role="alert">{open.error || returned.error}</p>}

    <h2>Em aberto</h2>
    <div className="sheet">
      {open.data?.length === 0 && <p className="empty">Nenhum livro emprestado.</p>}
      {open.data?.map(loan => <LoanRow key={loan.id} loan={loan} onReturn={setReturning} />)}
    </div>

    <h2>Já devolvidos</h2>
    <div className="sheet">
      {returned.data?.length === 0 && <p className="empty">Nenhuma devolução ainda.</p>}
      {returned.data?.map(loan => <LoanRow key={loan.id} loan={loan} />)}
    </div>

    <ReturnPanel open={!!returning} loanId={returning?.id} onClose={() => setReturning(undefined)} />
  </>
}
