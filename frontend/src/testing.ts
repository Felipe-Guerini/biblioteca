/** Ajuda dos testes: um servidor de mentira que guarda os pedidos recebidos. */
export function fakeServer(routes: Record<string, unknown>) {
  const fetch = vi.fn(async (path: string, init: RequestInit) => {
    const body = init.method === 'GET' ? routes[path] ?? routes[path.split('?')[0]] ?? [] : { id: 1 }
    return new Response(JSON.stringify(body), { status: 200 })
  })
  vi.stubGlobal('fetch', fetch)
  return fetch
}
