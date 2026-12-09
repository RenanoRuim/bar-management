export const productTypes = ['Bebidas', 'Lanches', 'Doces'] as const

export type ProductType = (typeof productTypes)[number]

export type StockSector = 'Bar' | 'Cozinha'
export const stockExitReasons = ['Venda', 'ConsumoInterno', 'Perda'] as const
export type StockExitReason = (typeof stockExitReasons)[number]

export type Product = {
  id: string
  name: string
  quantity: number
  salePrice: number | null
  type: ProductType | null
  sector: StockSector
}

export type ProductDetails = {
  name: string
  salePrice: number | null
  type: ProductType | null
}

export type InternalConsumptionReview = {
  id: string
  movementId: string
  productId: string
  quantity: number
  quantityAfter: number
  createdAtUtc: string
  createdByUserId: string | null
  reviewReason: string | null
}

export type AuthenticatedUser = {
  id: string
  email: string
  roles: string[]
}

export type LoginResponse = {
  accessToken: string
  expiresAtUtc: string
  user: AuthenticatedUser
}

export type OrderItemAdjustment = {
  id: string
  operationId: string
  quantityDelta: number
  reason: string
  createdAtUtc: string
  createdByUserId: string
}

export type OrderItem = {
  id: string
  productId: string | null
  menuDishId: string | null
  stockMovementId: string | null
  operationId: string
  name: string
  quantityAdded: number
  quantityRemaining: number
  unitPrice: number
  subtotal: number
  createdAtUtc: string
  createdByUserId: string
  adjustments: OrderItemAdjustment[]
}

export type Sale = {
  id: string
  orderId: string
  tableId: string
  tableName: string
  total: number
  status: 'Pendente' | 'Validada' | 'Devolvida'
  createdAtUtc: string
  closedByUserId: string
  reviewedAtUtc: string | null
  reviewedByUserId: string | null
  reviewReason: string | null
  items: OrderItem[]
}

const apiBaseUrl = '/api'
let accessToken: string | null = null

export class ApiError extends Error {
  readonly status: number

  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

export function setAccessToken(token: string | null): void {
  accessToken = token
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const headers = new Headers(init?.headers)
  headers.set('Accept', 'application/json')
  headers.set('Content-Type', 'application/json')
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)

  const response = await fetch(`${apiBaseUrl}${path}`, {
    ...init,
    headers,
  })

  if (!response.ok) {
    let message = `A API respondeu com o status ${response.status}.`

    try {
      const problem = (await response.json()) as {
        title?: string
        detail?: string
      }
      message = [problem.title, problem.detail].filter(Boolean).join(': ') || message
    } catch {
      // Some responses, such as a proxy error, may not contain JSON.
    }

    if (response.status === 401) accessToken = null
    throw new ApiError(message, response.status)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

export function login(email: string, password: string): Promise<LoginResponse> {
  return request<LoginResponse>('/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  })
}

export function getCurrentUser(): Promise<AuthenticatedUser> {
  return request<AuthenticatedUser>('/auth/me')
}

export function getPendingSales(): Promise<Sale[]> {
  return request<Sale[]>('/sales/pending')
}

export function reviewSale(saleId: string, validated: boolean, reason: string): Promise<Sale> {
  return request<Sale>(`/sales/${saleId}/${validated ? 'validate' : 'return'}`, {
    method: 'POST',
    body: JSON.stringify({ reason }),
  })
}

export function getProducts(): Promise<Product[]> {
  return request<Product[]>('/products')
}

export function getSectorProducts(sector: StockSector): Promise<Product[]> {
  return request<Product[]>(`/stock/${sector}/products`)
}

export function getPendingReviews(sector: StockSector): Promise<InternalConsumptionReview[]> {
  return request<InternalConsumptionReview[]>(`/stock/${sector}/internal-consumption/reviews`)
}

export function getRejectedReviews(sector: StockSector): Promise<InternalConsumptionReview[]> {
  return request<InternalConsumptionReview[]>(`/stock/${sector}/internal-consumption/reviews/rejected`)
}

export function reviewInternalConsumption(
  sector: StockSector,
  reviewId: string,
  approved: boolean,
  reason: string,
): Promise<void> {
  return request<void>(`/stock/${sector}/internal-consumption/reviews/${reviewId}`, {
    method: 'POST',
    body: JSON.stringify({ approved, reason }),
  })
}

export function compensateStock(
  sector: StockSector,
  productId: string,
  movementId: string,
  delta: number,
  justification: string,
): Promise<void> {
  return request<void>(`/stock/${sector}/products/${productId}/adjustments`, {
    method: 'POST',
    body: JSON.stringify({
      operationId: createOperationId(),
      compensatesMovementId: movementId,
      delta,
      justification,
    }),
  })
}

export function createSectorProduct(
  sector: StockSector,
  product: ProductDetails & { quantity: number },
): Promise<Product> {
  return request<Product>(`/stock/${sector}/products`, {
    method: 'POST',
    body: JSON.stringify(product),
  })
}

export function updateSectorProduct(
  sector: StockSector,
  id: string,
  product: ProductDetails,
): Promise<Product> {
  return request<Product>(`/stock/${sector}/products/${id}`, {
    method: 'PUT',
    body: JSON.stringify(product),
  })
}

export function deactivateSectorProduct(sector: StockSector, id: string): Promise<void> {
  return request<void>(`/stock/${sector}/products/${id}`, { method: 'DELETE' })
}

export function createProduct(product: ProductDetails & { quantity: number }): Promise<Product> {
  return request<Product>('/products', {
    method: 'POST',
    body: JSON.stringify(product),
  })
}

export function updateProduct(id: string, product: ProductDetails): Promise<Product> {
  return request<Product>(`/products/${id}`, {
    method: 'PUT',
    body: JSON.stringify(product),
  })
}

export function deactivateProduct(id: string): Promise<void> {
  return request<void>(`/products/${id}`, { method: 'DELETE' })
}

export function changeProductStock(
  sector: StockSector,
  id: string,
  movement: 'entries' | 'withdrawals',
  quantity: number,
  reason?: StockExitReason,
): Promise<void> {
  return request<void>(`/stock/${sector}/products/${id}/${movement}`, {
    method: 'POST',
    body: JSON.stringify({ operationId: createOperationId(), quantity, reason }),
  })
}

function createOperationId(): string {
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (character) => {
    const random = Math.floor(Math.random() * 16)
    const value = character === 'x' ? random : (random & 0x3) | 0x8
    return value.toString(16)
  })
}
