import { useEffect, useState } from 'react'
import { api } from './client'

/** Busca na API e busca de novo sempre que algo é gravado em qualquer tela. */
export function useLoad<T>(path: string) {
  const [data, setData] = useState<T>()
  const [error, setError] = useState('')
  const [version, setVersion] = useState(0)

  useEffect(() => {
    const changed = () => setVersion(v => v + 1)
    window.addEventListener('data-changed', changed)
    // O computador fica ligado: ao voltar, os atrasados e os cadastros podem ter mudado.
    window.addEventListener('focus', changed)
    return () => {
      window.removeEventListener('data-changed', changed)
      window.removeEventListener('focus', changed)
    }
  }, [])

  useEffect(() => {
    // Se a pessoa continuar digitando, a resposta antiga é ignorada.
    let old = false
    api<T>(path)
      .then(found => { if (!old) { setData(found); setError('') } })
      .catch((failure: Error) => { if (!old) setError(failure.message) })
    return () => { old = true }
  }, [path, version])

  return { data, error }
}
