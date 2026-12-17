import type { Reader } from './api/types'

export const readerDetail = (r: Reader) =>
  r.type === 'student' ? `Aluno, ${r.className}` : r.type === 'teacher' ? 'Professor' : 'Funcionário'

/** "2026-12-07" vira "07/12". Sem passar por Date, para o fuso não mudar o dia. */
export const shortDate = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`

/** A data daqui a tantos dias, no relógio do computador. */
export function dayFromToday(days: number) {
  const date = new Date()
  date.setDate(date.getDate() + days)
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
}

/** Como shortDate, mas com o ano quando não é o de agora. */
export const loanDate = (iso: string) =>
  iso.startsWith(String(new Date().getFullYear())) ? shortDate(iso) : `${shortDate(iso)}/${iso.slice(0, 4)}`
