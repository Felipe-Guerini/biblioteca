import { useState, type ReactNode } from 'react'

/** Campo de busca com resultados grandes para tocar. Depois de escolher, mostra a escolha com "Trocar". */
export function Picker<T>({ id, label, items, chosen, getLabel, getDetail, onPick, emptyText }: {
  id: string
  label: string
  items: T[] | undefined
  chosen: T | undefined
  getLabel: (item: T) => string
  getDetail: (item: T) => ReactNode
  onPick: (item: T | undefined) => void
  emptyText: string
}) {
  const [term, setTerm] = useState('')
  const plain = (s: string) => s.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase().trim()

  if (chosen) return <>
    <p className="label">{label}</p>
    <div className="found chosen">
      <div><b>{getLabel(chosen)}</b><br />{getDetail(chosen)}</div>
      <button type="button" className="btn" onClick={() => onPick(undefined)}>Trocar</button>
    </div>
  </>

  const found = items?.filter(item => plain(`${getLabel(item)} ${getDetail(item)}`).includes(plain(term)))

  return <>
    <label htmlFor={id}>{label}</label>
    <input id={id} type="search" placeholder="Digite para procurar" autoComplete="off"
      value={term} onChange={e => setTerm(e.target.value)} />
    <div className="picks">
      {!found && <p className="empty">Carregando...</p>}
      {found?.length === 0 && <p className="empty">{emptyText}</p>}
      {found?.map((item, i) => (
        <button type="button" key={i} onClick={() => { setTerm(''); onPick(item) }}>
          {getLabel(item)}
          <small>{getDetail(item)}</small>
        </button>
      ))}
    </div>
  </>
}
