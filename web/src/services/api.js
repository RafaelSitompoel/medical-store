// Satu pintu untuk semua data. Default: IndexedDB (tanpa jaringan sama sekali).
// Jika kelak ada server REST sendiri, buat file .env.local berisi:
//   VITE_API_URL=http://localhost:3000/api
import { localRequest, ApiError } from './localApi'

const BASE = import.meta.env.VITE_API_URL

async function httpRequest(method, path, body) {
  const res = await fetch(BASE + path, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: body && method !== 'GET' ? JSON.stringify(body) : undefined,
  })
  const data = await res.json().catch(() => null)
  if (!res.ok) throw new ApiError(data?.message || `Server error ${res.status}`, res.status, data?.fields)
  return data
}

const request = BASE ? httpRequest : localRequest

export const api = {
  get: (path) => request('GET', path),
  post: (path, body) => request('POST', path, body),
  put: (path, body) => request('PUT', path, body),
  delete: (path) => request('DELETE', path),
}
