import type { City, LetterReceipt, LetterStatus, ProblemDetails } from './types'

export class ApiError extends Error {
  readonly problem: ProblemDetails

  constructor(problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? 'Request failed')
    this.problem = problem
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, {
    ...init,
    headers: { 'content-type': 'application/json', ...init?.headers },
  })

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails
    throw new ApiError({ status: response.status, ...problem })
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export const api = {
  cities: () => request<City[]>('/api/cities'),

  sendLetter: (body: { firstName: string; cityId: string; wish: string }) =>
    request<LetterReceipt>('/api/letters', { method: 'POST', body: JSON.stringify(body) }),

  letter: (trackingCode: string) => request<LetterStatus>(`/api/letters/${encodeURIComponent(trackingCode)}`),

  startStorm: () => request<{ endsAt: string | null }>('/api/workshop/storm', { method: 'POST' }),

  rescue: (orderId: string) => request<void>(`/api/workshop/help-desk/${orderId}/rescue`, { method: 'POST' }),
}
