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
  imageUrl?: string | null
}

export type ProductDetails = {
  name: string
  salePrice: number | null
  type: ProductType | null
  imageUrl?: string | null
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

export type EmployeeAccount = {
  id: string
  email: string
  isActive: boolean
  isLockedOut: boolean
  lockoutEndUtc: string | null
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

export type RestaurantTable = {
  id: string
  name: string
}

export type DiningOrder = {
  id: string
  tableId: string
  tableName: string
  status: 'Aberto' | 'Fechado'
  createdAtUtc: string
  createdByUserId: string
  closedAtUtc: string | null
  closedByUserId: string | null
  total: number
  items: OrderItem[]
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

export type FinancialCategoryKind = 'Receita' | 'Despesa'
export type FinancialEntryKind = 'Receber' | 'Pagar'
export type FinancialEntryStatus = 'Pendente' | 'Parcial' | 'Pago' | 'Vencido' | 'Cancelado'
export type PaymentMethod = 'Dinheiro' | 'PIX' | 'CartaoDebito' | 'CartaoCredito'
export type FinancialPaymentStatus = 'Confirmado' | 'Estornado'

export type FinancialCategory = {
  id: string
  name: string
  kind: FinancialCategoryKind
  isActive: boolean
}

export type FinancialPayment = {
  id: string
  entryId: string
  operationId: string
  amount: number
  method: PaymentMethod
  paidAtUtc: string
  createdAtUtc: string
  createdByUserId: string
  status: FinancialPaymentStatus
  estornadoAtUtc: string | null
  estornadoByUserId: string | null
  estornoReason: string | null
  estornoOperationId: string | null
  note: string | null
}

export type FinancialEntry = {
  id: string
  kind: FinancialEntryKind
  categoryId: string
  categoryName: string
  description: string
  amount: number
  adjustedAmount: number
  paidAmount: number
  remainingAmount: number
  competenceDateUtc: string
  dueDateUtc: string
  status: FinancialEntryStatus
  createdAtUtc: string
  createdByUserId: string
  cancelledAtUtc: string | null
  cancelledByUserId: string | null
  cancellationReason: string | null
  saleId: string | null
  supplier: string | null
  payments: FinancialPayment[]
  adjustments: unknown[]
}

export type FinanceAmountGroup = {
  label: string
  amount: number
}

export type FinanceDashboardComparison = {
  validatedSales: number
  competenceReceipts: number
  competencePayments: number
  cashInflows: number
  cashOutflows: number
}

export type FinanceDashboard = {
  currency: string
  startUtc: string
  endUtc: string
  previousStartUtc: string
  previousEndUtc: string
  validatedSales: number
  pendingSales: number
  pendingSalesCount: number
  returnedSales: number
  returnedSalesCount: number
  competenceReceipts: number
  competencePayments: number
  cashInflows: number
  cashOutflows: number
  overdueReceivables: number
  overduePayables: number
  receivablesOutstanding: number
  payablesOutstanding: number
  receivablesByCategory: FinanceAmountGroup[]
  payablesByCategory: FinanceAmountGroup[]
  cashInflowsByMethod: FinanceAmountGroup[]
  cashOutflowsByMethod: FinanceAmountGroup[]
  comparison: FinanceDashboardComparison
}

export type DailyMenuStatus = 'Rascunho' | 'Publicado'

export type DailyMenuItem = {
  id: string
  dishId: string
  dishName: string
  price: number
  displayOrder: number
  isAvailable: boolean
}

export type DailyMenu = {
  id: string
  menuDate: string
  status: DailyMenuStatus
  createdAtUtc: string
  createdByUserId: string
  publishedAtUtc: string | null
  publishedByUserId: string | null
  items: DailyMenuItem[]
}

export type WorkInterval = {
  id: string
  operationId: string
  startedAtUtc: string
  endedAtUtc: string | null
  endOperationId: string | null
  breakMinutes: number
}

export type WorkShiftCorrection = {
  id: string
  intervalId: string | null
  fieldName: string
  previousValue: string | null
  newValue: string | null
  correctedByUserId: string
  reason: string
  operationId: string
  createdAtUtc: string
}

export type WorkShift = {
  id: string
  employeeUserId: string
  employeeEmail?: string | null
  operationId: string
  startedAtUtc: string
  endedAtUtc: string | null
  endOperationId: string | null
  status: 'Aberto' | 'Fechado' | 'Corrigido'
  grossMinutes: number
  breakMinutes: number
  netMinutes: number
  intervals: WorkInterval[]
  corrections: WorkShiftCorrection[]
}

export type MenuDish = {
  id: string
  name: string
  salePrice: number
  createdAtUtc: string
  createdByUserId: string
  updatedAtUtc: string | null
  updatedByUserId: string | null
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
  if (!(init?.body instanceof FormData)) {
    headers.set('Content-Type', 'application/json')
  }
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
        errors?: Record<string, string[]>
      }
      const validationMessages = problem.errors
        ? Object.values(problem.errors).flat()
        : []
      message =
        validationMessages.join(' ') ||
        [problem.title, problem.detail].filter(Boolean).join(': ') ||
        message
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

export function getFinanceCategories(kind?: FinancialCategoryKind): Promise<FinancialCategory[]> {
  const query = kind ? `?kind=${kind}` : ''
  return request<FinancialCategory[]>(`/finance/categories${query}`)
}

export function createFinanceCategory(
  name: string,
  kind: FinancialCategoryKind,
): Promise<FinancialCategory> {
  return request<FinancialCategory>('/finance/categories', {
    method: 'POST',
    body: JSON.stringify({ name, kind }),
  })
}

export function updateFinanceCategory(
  id: string,
  name: string,
): Promise<FinancialCategory> {
  return request<FinancialCategory>(`/finance/categories/${id}`, {
    method: 'PUT',
    body: JSON.stringify({ name }),
  })
}

export function deactivateFinanceCategory(id: string): Promise<void> {
  return request<void>(`/finance/categories/${id}`, {
    method: 'DELETE',
  })
}

export function getFinanceEntries(
  kind?: FinancialEntryKind,
  status?: FinancialEntryStatus,
): Promise<FinancialEntry[]> {
  const params = new URLSearchParams()
  if (kind) params.set('kind', kind)
  if (status) params.set('status', status)
  const query = params.size ? `?${params.toString()}` : ''
  return request<FinancialEntry[]>(`/finance/entries${query}`)
}

export function createPayable(payload: {
  categoryId: string
  description: string
  amount: number
  competenceDateUtc: string
  dueDateUtc: string
  supplier?: string
}): Promise<FinancialEntry> {
  return request<FinancialEntry>('/finance/payables', {
    method: 'POST',
    body: JSON.stringify(payload),
  })
}

export function registerFinancePayment(
  entryId: string,
  amount: number,
  method: PaymentMethod,
  paidAtUtc: string,
  note?: string,
): Promise<FinancialEntry> {
  return request<FinancialEntry>(`/finance/entries/${entryId}/payments`, {
    method: 'POST',
    body: JSON.stringify({
      operationId: createOperationId(),
      amount,
      method,
      paidAtUtc,
      note,
    }),
  })
}

export function estornarFinancePayment(
  paymentId: string,
  reason: string,
): Promise<FinancialEntry> {
  return request<FinancialEntry>(`/finance/payments/${paymentId}/estornar`, {
    method: 'POST',
    body: JSON.stringify({ operationId: createOperationId(), reason }),
  })
}

export function cancelFinanceEntry(entryId: string, reason: string): Promise<FinancialEntry> {
  return request<FinancialEntry>(`/finance/entries/${entryId}/cancel`, {
    method: 'POST',
    body: JSON.stringify({ reason }),
  })
}

export function getFinanceDashboard(
  startUtc: string,
  endUtc: string,
): Promise<FinanceDashboard> {
  const params = new URLSearchParams({
    start: startUtc,
    end: endUtc,
  })
  return request<FinanceDashboard>(`/reports/finance/dashboard?${params.toString()}`)
}

export function getDailyMenu(date: string): Promise<DailyMenu> {
  return request<DailyMenu>(`/daily-menus/${date}`)
}

export function getMenuDishes(): Promise<MenuDish[]> {
  return request<MenuDish[]>('/menu/dishes')
}

export function createMenuDish(name: string, salePrice: number): Promise<MenuDish> {
  return request<MenuDish>('/menu/dishes', {
    method: 'POST',
    body: JSON.stringify({ name, salePrice }),
  })
}

export function updateMenuDish(
  dishId: string,
  name: string,
  salePrice: number,
): Promise<MenuDish> {
  return request<MenuDish>(`/menu/dishes/${dishId}`, {
    method: 'PUT',
    body: JSON.stringify({ name, salePrice }),
  })
}

export function getTables(): Promise<RestaurantTable[]> {
  return request<RestaurantTable[]>('/tables')
}

export function createTable(name: string): Promise<RestaurantTable> {
  return request<RestaurantTable>('/tables', {
    method: 'POST',
    body: JSON.stringify({ name }),
  })
}

export function deactivateTable(tableId: string): Promise<void> {
  return request<void>(`/tables/${tableId}`, { method: 'DELETE' })
}

export function getActiveOrders(tableId: string): Promise<DiningOrder[]> {
  return request<DiningOrder[]>(`/tables/${tableId}/orders`)
}

export function createDiningOrder(tableId: string): Promise<DiningOrder> {
  return request<DiningOrder>(`/tables/${tableId}/orders`, { method: 'POST' })
}

export function addOrderItem(
  orderId: string,
  item: {
    productId?: string
    menuDishId?: string
    quantity: number
    operationId: string
  },
): Promise<{ alreadyApplied: boolean; order: DiningOrder }> {
  return request<{ alreadyApplied: boolean; order: DiningOrder }>(
    `/orders/${orderId}/items`,
    {
      method: 'POST',
      body: JSON.stringify(item),
    },
  )
}

export function reduceOrderItem(
  orderId: string,
  itemId: string,
  quantity: number,
  operationId: string,
  reason: string,
): Promise<{ alreadyApplied: boolean; order: DiningOrder }> {
  return request<{ alreadyApplied: boolean; order: DiningOrder }>(
    `/orders/${orderId}/items/${itemId}/reductions`,
    {
      method: 'POST',
      body: JSON.stringify({ quantity, operationId, reason }),
    },
  )
}

export function closeDiningOrder(orderId: string): Promise<Sale> {
  return request<Sale>(`/orders/${orderId}/close`, { method: 'POST' })
}

export function getTodayDailyMenu(): Promise<DailyMenu> {
  return request<DailyMenu>('/daily-menus/today')
}

export function getRecentDailyMenus(): Promise<DailyMenu[]> {
  return request<DailyMenu[]>('/daily-menus?take=30')
}

export function saveDailyMenu(
  date: string,
  items: Array<{
    dishId: string
    displayOrder: number
    isAvailable: boolean
    price?: number
  }>,
): Promise<DailyMenu> {
  return request<DailyMenu>(`/daily-menus/${date}`, {
    method: 'PUT',
    body: JSON.stringify({ menuDate: date, items }),
  })
}

export function publishDailyMenu(date: string): Promise<DailyMenu> {
  return request<DailyMenu>(`/daily-menus/${date}/publish`, {
    method: 'POST',
  })
}

export function copyDailyMenu(sourceDate: string, targetDate: string): Promise<DailyMenu> {
  return request<DailyMenu>('/daily-menus/copy', {
    method: 'POST',
    body: JSON.stringify({ sourceDate, targetDate }),
  })
}

export function setDailyMenuAvailability(
  date: string,
  dishId: string,
  isAvailable: boolean,
): Promise<DailyMenu> {
  return request<DailyMenu>(
    `/daily-menus/${date}/items/${dishId}/availability`,
    {
      method: 'PUT',
      body: JSON.stringify({ isAvailable }),
    },
  )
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

export function getTeamWorkHours(
  startUtc: string,
  endUtc: string,
  employeeUserId?: string,
): Promise<WorkShift[]> {
  const params = new URLSearchParams({ start: startUtc, end: endUtc })
  if (employeeUserId) params.set('employeeUserId', employeeUserId)
  return request<WorkShift[]>(`/work-hours/team?${params.toString()}`)
}

export function correctWorkShift(
  shiftId: string,
  startedAtUtc: string | null,
  endedAtUtc: string | null,
  reason: string,
  intervalId?: string,
): Promise<WorkShift> {
  return request<WorkShift>(`/work-hours/shifts/${shiftId}/corrections`, {
    method: 'POST',
    body: JSON.stringify({
      operationId: createOperationId(),
      intervalId,
      startedAtUtc,
      endedAtUtc,
      reason,
    }),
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
  product: {
    name: string
    quantity: number
    salePrice?: number | null
    type?: ProductType | null
    imageUrl?: string | null
  },
): Promise<Product> {
  return request<Product>(`/stock/${sector}/products`, {
    method: 'POST',
    body: JSON.stringify(product),
  })
}

export function uploadProductImage(
  sector: StockSector,
  id: string,
  file: File,
): Promise<Product> {
  const formData = new FormData()
  formData.append('file', file)
  return request<Product>(`/stock/${sector}/products/${id}/image`, {
    method: 'POST',
    body: formData,
  })
}

export function removeProductImage(
  sector: StockSector,
  id: string,
): Promise<Product> {
  return request<Product>(`/stock/${sector}/products/${id}/image`, {
    method: 'DELETE',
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

export function createOperationId(): string {
  return globalThis.crypto.randomUUID()
}

export function getEmployees(): Promise<EmployeeAccount[]> {
  return request<EmployeeAccount[]>('/accounts/employees')
}

export function createEmployee(
  email: string,
  password: string,
): Promise<AuthenticatedUser> {
  return request<AuthenticatedUser>('/accounts/employees', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  })
}

export function deactivateEmployee(id: string): Promise<EmployeeAccount> {
  return request<EmployeeAccount>(`/accounts/employees/${id}/deactivate`, {
    method: 'POST',
  })
}

export function reactivateEmployee(id: string): Promise<EmployeeAccount> {
  return request<EmployeeAccount>(`/accounts/employees/${id}/reactivate`, {
    method: 'POST',
  })
}

export function resetEmployeePassword(
  id: string,
  newPassword: string,
): Promise<void> {
  return request<void>(`/accounts/employees/${id}/reset-password`, {
    method: 'POST',
    body: JSON.stringify({ newPassword }),
  })
}
