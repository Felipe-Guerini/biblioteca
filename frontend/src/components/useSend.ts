import { useState } from 'react'

/** Envio de um formulário: trava o botão enquanto envia e guarda o erro. */
export function useSend() {
  const [sending, setSending] = useState(false)
  const [error, setError] = useState('')

  async function send(action: () => Promise<unknown>, done: () => void) {
    setSending(true)
    setError('')
    try {
      await action()
      done()
    } catch (failure) {
      setError((failure as Error).message)
    }
    setSending(false)
  }

  return { sending, error, send }
}
