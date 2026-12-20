// Shared types across all layers. No ApiResponse envelope — the .NET backend
// returns raw DTOs on 2xx and ProblemDetails (RFC 7807) on 4xx/5xx; $fetch
// throws on non-2xx, so callers try/catch and read the body as T.

export interface PaginatedResponse<T> {
  items: T[]
  totalCount: number
  pageNumber: number
  pageSize: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  errors?: Record<string, string[]>
}
