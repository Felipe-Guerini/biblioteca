/** Os mesmos nomes que a API devolve. */
export type Book = {
  id: number
  title: string
  author: string
  genre: string
  copies: number
  available: number
}

export type ReaderType = 'student' | 'teacher' | 'staff'
export type Reader = { id: number; name: string; type: ReaderType; className: string | null }
