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

export type Loan = {
  id: number
  bookId: number
  bookTitle: string
  bookAuthor: string
  readerId: number
  readerName: string
  loanedOn: string
  dueOn: string
  returnedOn: string | null
  daysLate: number
}

export type Summary = { titles: number; copies: number; available: number; loaned: number; late: Loan[] }
