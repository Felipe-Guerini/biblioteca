import { useState } from 'react'

/** "Arquivar" sempre pergunta antes, dizendo o nome do que vai sair. */
export function ArchiveButton({ label, name, disabled, onConfirm }: {
  label: string
  name: string
  disabled: boolean
  onConfirm: () => void
}) {
  const [confirming, setConfirming] = useState(false)

  if (!confirming) return <button type="button" className="btn confirm" onClick={() => setConfirming(true)}>{label}</button>

  return (
    <div className="found">
      <p>Arquivar “{name}”? Ele sai da lista.</p>
      <button type="button" className="btn solid" disabled={disabled} onClick={onConfirm}>Sim, arquivar</button>{' '}
      <button type="button" className="btn" onClick={() => setConfirming(false)}>Não, voltar</button>
    </div>
  )
}
