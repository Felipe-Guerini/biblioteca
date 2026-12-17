import { createContext, useCallback, useContext, useRef, useState, type ReactNode } from 'react'

type Undo = () => Promise<void>
type Show = (message: string, undo?: Undo) => void

const Context = createContext<Show>(() => {})
export const useToast = () => useContext(Context)

/** Aviso no rodapé, com "Desfazer" quando fizer sentido. Some em 8 segundos. */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<{ message: string; undo?: Undo; failed?: boolean }>()
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined)

  const show = useCallback<Show>((message, undo) => {
    clearTimeout(timer.current)
    setToast({ message, undo })
    timer.current = setTimeout(() => setToast(undefined), 8000)
  }, [])

  async function undoNow(undo: Undo) {
    setToast(undefined)
    try {
      await undo()
      show('Desfeito')
    } catch (error) {
      clearTimeout(timer.current)
      setToast({ message: (error as Error).message, failed: true })
    }
  }

  return (
    <Context.Provider value={show}>
      {children}
      <div id="toast" role="status" className={toast?.failed ? 'failed' : undefined}>
        {toast?.message}
        {toast?.undo && <button type="button" onClick={() => undoNow(toast.undo!)}>Desfazer</button>}
        {toast?.failed && <button type="button" onClick={() => setToast(undefined)}>Fechar</button>}
      </div>
    </Context.Provider>
  )
}
