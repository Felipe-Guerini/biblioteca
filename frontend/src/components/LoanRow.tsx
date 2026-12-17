import type { Loan } from '../api/types'
import { shortDate } from '../format'

/** Uma linha de empréstimo. Atrasado ganha borda vermelha e o número de dias. */
export function LoanRow({ loan, onReturn }: { loan: Loan; onReturn?: (loan: Loan) => void }) {
  return (
    <div className={loan.daysLate ? 'row late' : 'row'}>
      <div>
        <b>{loan.bookTitle}</b>
        <small>{loan.bookAuthor}</small>
      </div>
      <div>
        {loan.readerName}
        <small>
          Saiu {shortDate(loan.loanedOn)}, {loan.returnedOn ? `voltou ${shortDate(loan.returnedOn)}` : `devolver até ${shortDate(loan.dueOn)}`}
        </small>
        {loan.daysLate > 0 && <small className="bad">Atrasado há {loan.daysLate} {loan.daysLate === 1 ? 'dia' : 'dias'}</small>}
      </div>
      {onReturn && !loan.returnedOn
        ? <button type="button" className="btn" aria-label={`Devolver ${loan.bookTitle}, com ${loan.readerName}`} onClick={() => onReturn(loan)}>Devolver</button>
        : <span />}
    </div>
  )
}
