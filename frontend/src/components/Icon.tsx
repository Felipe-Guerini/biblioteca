// Desenhos usados no sistema. Sempre acompanhados de texto.
const paths = {
  home: 'M3 11 12 4l9 7M5 10v10h14V10',
  book: 'M5 4h14v16H7a2 2 0 0 1-2-2zM5 18a2 2 0 0 1 2-2h12',
  swap: 'M4 8h15m-4-4 4 4-4 4M20 16H5m4-4-4 4 4 4',
  people: 'M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM2 21a7 7 0 0 1 14 0M17 4a4 4 0 0 1 0 7M19 15a7 7 0 0 1 3 6',
  gear: 'M4 7h10m4 0h2M4 17h2m4 0h10M16 5v4M8 15v4',
  out: 'M4 4h10v16H4zM11 12h10m-4-4 4 4-4 4',
  back: 'M10 4h10v16H10zM13 12H3m4-4-4 4 4 4',
  plus: 'M12 5v14M5 12h14',
}

export type IconName = keyof typeof paths

export function Icon({ name }: { name: IconName }) {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d={paths[name]} />
    </svg>
  )
}
