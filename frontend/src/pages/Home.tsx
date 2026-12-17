import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import type { Loan, Summary } from '../api/types'
import { useLoad } from '../api/useLoad'
import { Icon } from '../components/Icon'
import { LendPanel } from '../components/LendPanel'
import { LoanRow } from '../components/LoanRow'
import { Panel } from '../components/Panel'
import { ReturnPanel } from '../components/ReturnPanel'
import { useToast } from '../components/Toast'
import { BookForm } from './Books'

/** Tela inicial: os três botões do dia a dia, a busca, os totais e os atrasados. */
export function Home() {
  const { data, error } = useLoad<Summary>('/api/summary')
  const backup = useLoad<{ warning: string | null }>('/api/backup')
  const [panel, setPanel] = useState<'lend' | 'return' | 'add'>()
  const [returning, setReturning] = useState<Loan>()
  const navigate = useNavigate()
  const toast = useToast()
  const close = () => { setPanel(undefined); setReturning(undefined) }

  return <>
    <h1>O que você quer fazer?</h1>
    {backup.data?.warning && <p className="warning" role="alert">{backup.data.warning}</p>}
    {error && <p className="bad" role="alert">{error}</p>}

    <div className="actions">
      <button type="button" className="act main" onClick={() => setPanel('lend')}><Icon name="out" />Emprestar livro</button>
      <button type="button" className="act" onClick={() => setPanel('return')}><Icon name="back" />Devolver livro</button>
      <button type="button" className="act" onClick={() => setPanel('add')}><Icon name="plus" />Cadastrar livro</button>
    </div>

    <label htmlFor="search">Procurar um livro</label>
    <input id="search" type="search" placeholder="Título, autor ou gênero" value=""
      onChange={e => navigate(`/acervo?q=${encodeURIComponent(e.target.value)}`)} />

    {data && <p className="totals">
      <b>{data.titles}</b> títulos e <b>{data.copies}</b> exemplares: <b>{data.available}</b> na estante, <b>{data.loaned}</b> emprestados.
    </p>}

    <h2>Atrasados</h2>
    <div className="sheet">
      {data?.late?.length === 0 && <p className="empty">Nenhum livro atrasado.</p>}
      {data?.late?.map(loan => <LoanRow key={loan.id} loan={loan} onReturn={l => { setReturning(l); setPanel('return') }} />)}
    </div>

    <LendPanel open={panel === 'lend'} onClose={close} />
    <ReturnPanel open={panel === 'return'} loanId={returning?.id} onClose={close} />
    <Panel title="Cadastrar livro" open={panel === 'add'} onClose={close}>
      {panel === 'add' && <BookForm onDone={message => { close(); toast(message) }} />}
    </Panel>
  </>
}
