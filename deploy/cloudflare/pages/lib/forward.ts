/** Sends a request on to the API Worker, passing the real client IP for per-client rate limits. */
export function forward(request: Request, api: Fetcher): Promise<Response> {
  const headers = new Headers(request.headers)
  const clientIp = request.headers.get('CF-Connecting-IP')
  if (clientIp) headers.set('X-Forwarded-For', clientIp) // overwrite anything the client sent
  headers.set('X-Forwarded-Proto', 'https')
  return api.fetch(new Request(request, { headers }))
}

export interface Env {
  API: Fetcher
}
