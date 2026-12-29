export interface Category { id: number; name: string; color: string }
export interface Transaction { id: number; categoryId: number | null; amount: number; date: string; description: string }
export interface User { id: number; email: string; username: string }
export interface TransactionInput { amount: number; date: string; description: string }

interface Problem { detail?: string; errors?: Record<string, string[]>; categories?: Category[] }

export class ApiError extends Error {
  constructor(readonly status: number, readonly problem: Problem) {
    super(problem.detail ?? `HTTP ${status}`)
  }

  hasFieldError(field: string) {
    return this.problem.errors?.[field] !== undefined
  }
}

const TOKEN_KEY = 'token'
let onLoggedOut = () => {}

export const session = {
  isActive: () => localStorage.getItem(TOKEN_KEY) !== null,
  start: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  end: () => {
    localStorage.removeItem(TOKEN_KEY)
    onLoggedOut()
  },
  onEnd: (callback: () => void) => { onLoggedOut = callback },
}

async function request<T>(method: string, path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const token = localStorage.getItem(TOKEN_KEY)
  const response = await fetch(`/api/${path}`, {
    method,
    signal,
    headers: {
      ...(body !== undefined && { 'Content-Type': 'application/json' }),
      ...(token && { Authorization: `Bearer ${token}` }),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (response.ok) {
    return (response.status === 204 ? undefined : await response.json()) as T
  }
  if (response.status === 401 && token) {
    session.end()
  }
  throw new ApiError(response.status, await response.json().catch(() => ({})))
}

export const api = {
  login: (email: string, password: string) => request<{ token: string }>('POST', 'auth/login', { email, password }),
  loginWithGoogle: (idToken: string) => request<{ token: string }>('POST', 'auth/google', { idToken }),
  register: (email: string, username: string, password: string) =>
    request<User>('POST', 'auth/register', { email, username, password }),
  forgotPassword: (email: string) => request<void>('POST', 'auth/forgot-password', { email }),
  resetPassword: (code: string, newPassword: string) => request<void>('POST', 'auth/reset-password', { code, newPassword }),
  me: () => request<User>('GET', 'users/me'),

  categories: () => request<Category[]>('GET', 'categories'),
  addCategory: (name: string, color?: string) => request<Category>('POST', 'categories', { name, color }),
  updateCategory: (id: number, name: string, color: string) => request<Category>('PUT', `categories/${id}`, { name, color }),
  deleteCategory: (id: number) => request<void>('DELETE', `categories/${id}`),

  transactions: (from: string, to: string, signal: AbortSignal) =>
    request<Transaction[]>('GET', `transaction?from=${from}&to=${to}`, undefined, signal),
  // AI chooses the category.
  addTransaction: (data: TransactionInput) => request<Transaction>('POST', 'transaction', data),
  addTransactionManually: (data: TransactionInput, categoryId: number) =>
    request<Transaction>('POST', 'transaction/manual', { ...data, categoryId }),
  updateTransaction: (id: number, data: TransactionInput, categoryId: number) =>
    request<Transaction>('PUT', `transaction/${id}`, { ...data, categoryId }),
  deleteTransaction: (id: number) => request<void>('DELETE', `transaction/${id}`),
}

/** Turns an error into a message for the user. `messages` describes statuses specific to the action. */
export function describeError(error: unknown, messages: Record<number, string> = {}): string {
  if (!(error instanceof ApiError)) return 'Brak połączenia z serwerem. Sprawdź, czy API działa.'
  if (messages[error.status]) return messages[error.status]
  if (error.status === 401) return 'Sesja wygasła. Zaloguj się ponownie.'
  if (error.status === 400) return 'Popraw dane w formularzu.'
  if (error.status === 404) return 'Ten element już nie istnieje. Odśwież stronę.'
  return 'Serwer nie odpowiada poprawnie. Spróbuj ponownie za chwilę.'
}
