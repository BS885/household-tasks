import axios, { AxiosError } from 'axios'

const MUTATING_METHODS = ['post', 'put', 'patch', 'delete']

export class ApiError extends Error {
  readonly status: number
  readonly fieldCodes: Record<string, string[]>

  constructor(status: number, fieldCodes: Record<string, string[]> = {}) {
    super(`Request failed with status ${status}`)
    this.status = status
    this.fieldCodes = fieldCodes
  }
}

export const api = axios.create({
  baseURL: '',
  withCredentials: true,
})


api.interceptors.request.use(async (config) => {
  const method = (config.method ?? 'get').toLowerCase()

  if (MUTATING_METHODS.includes(method)) {
    const response = await axios.get<{ token: string }>('/api/auth/csrf', { withCredentials: true })
    config.headers['X-CSRF-TOKEN'] = response.data.token
  }
  return config
})

// Runs on every answer. A failure becomes an ApiError so callers handle one type only.
api.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    if (axios.isAxiosError(error)) {
      const failure = error as AxiosError<{ errors?: Record<string, string[]> }>
      // status 0 means no answer at all (server down or no network).
      throw new ApiError(failure.response?.status ?? 0, failure.response?.data?.errors ?? {})
    }
    throw error
  },
)
