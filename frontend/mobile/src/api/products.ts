import { Platform } from 'react-native';
import * as SecureStore from 'expo-secure-store';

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
  id: string;
  movementId: string;
  productId: string;
  quantity: number;
  quantityAfter: number;
  createdAtUtc: string;
  createdByUserId: string | null;
  reviewReason: string | null;
}

export type AuthenticatedUser = {
  id: string;
  email: string;
  roles: string[];
};

export type LoginResponse = {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthenticatedUser;
};

export type RestaurantTable = {
  id: string;
  name: string;
};

export type MenuDish = {
  id: string;
  name: string;
  salePrice: number;
};

export type OrderItemAdjustment = {
  id: string;
  operationId: string;
  quantityDelta: number;
  reason: string;
  createdAtUtc: string;
  createdByUserId: string;
};

export type OrderItem = {
  id: string;
  productId: string | null;
  menuDishId: string | null;
  stockMovementId: string | null;
  operationId: string;
  name: string;
  quantityAdded: number;
  quantityRemaining: number;
  unitPrice: number;
  subtotal: number;
  createdAtUtc: string;
  createdByUserId: string;
  adjustments: OrderItemAdjustment[];
};

export type DiningOrder = {
  id: string;
  tableId: string;
  tableName: string;
  status: 'Aberto' | 'Fechado';
  createdAtUtc: string;
  createdByUserId: string;
  closedAtUtc: string | null;
  closedByUserId: string | null;
  total: number;
  items: OrderItem[];
};

const apiBaseUrl = (
  process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:5080/api'
).replace(/\/+$/, '')
let accessToken: string | null = null;

export class ApiError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

export async function readAccessToken(): Promise<string | null> {
  if (Platform.OS === 'web') return accessToken;
  return SecureStore.getItemAsync('bar-management-access-token');
}

export async function storeAccessToken(token: string): Promise<void> {
  accessToken = token;
  if (Platform.OS !== 'web') {
    await SecureStore.setItemAsync('bar-management-access-token', token);
  }
}

export async function clearAccessToken(): Promise<void> {
  accessToken = null;
  if (Platform.OS !== 'web') {
    await SecureStore.deleteItemAsync('bar-management-access-token');
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(`${apiBaseUrl}${path}`, {
      ...init,
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
        ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
        ...init?.headers,
      },
    })
  } catch {
    throw new Error(
      `Não foi possível conectar à API em ${apiBaseUrl}. Confira se a API está em execução e se o endereço está correto.`,
    )
  }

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

    if (response.status === 401) await clearAccessToken();
    throw new ApiError(message, response.status);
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
  });
}

export function getCurrentUser(): Promise<AuthenticatedUser> {
  return request<AuthenticatedUser>('/auth/me');
}

export function getTables(): Promise<RestaurantTable[]> {
  return request<RestaurantTable[]>('/tables');
}

export function createTable(name: string): Promise<RestaurantTable> {
  return request<RestaurantTable>('/tables', {
    method: 'POST',
    body: JSON.stringify({ name }),
  });
}

export function getActiveOrders(tableId: string): Promise<DiningOrder[]> {
  return request<DiningOrder[]>(`/tables/${tableId}/orders`);
}

export function getMenuDishes(): Promise<MenuDish[]> {
  return request<MenuDish[]>('/menu/dishes');
}

export function createMenuDish(name: string, salePrice: number): Promise<MenuDish> {
  return request<MenuDish>('/menu/dishes', {
    method: 'POST',
    body: JSON.stringify({ name, salePrice }),
  });
}

export function updateMenuDish(
  dishId: string,
  name: string,
  salePrice: number,
): Promise<MenuDish> {
  return request<MenuDish>(`/menu/dishes/${dishId}`, {
    method: 'PUT',
    body: JSON.stringify({ name, salePrice }),
  });
}

export function createDiningOrder(tableId: string): Promise<DiningOrder> {
  return request<DiningOrder>(`/tables/${tableId}/orders`, { method: 'POST' });
}

export function addOrderItem(
  orderId: string,
  item: { productId?: string; menuDishId?: string; quantity: number; operationId: string },
): Promise<{ alreadyApplied: boolean; order: DiningOrder }> {
  return request<{ alreadyApplied: boolean; order: DiningOrder }>(`/orders/${orderId}/items`, {
    method: 'POST',
    body: JSON.stringify(item),
  });
}

export function reduceOrderItem(
  orderId: string,
  itemId: string,
  quantity: number,
  operationId: string,
  reason: string,
): Promise<{ alreadyApplied: boolean; order: DiningOrder }> {
  return request<{ alreadyApplied: boolean; order: DiningOrder }>(`/orders/${orderId}/items/${itemId}/reductions`, {
    method: 'POST',
    body: JSON.stringify({ quantity, operationId, reason }),
  });
}

export function closeDiningOrder(orderId: string): Promise<void> {
  return request<void>(`/orders/${orderId}/close`, { method: 'POST' });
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

export function createOperationId(): string {
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (character) => {
    const random = Math.floor(Math.random() * 16)
    const value = character === 'x' ? random : (random & 0x3) | 0x8
    return value.toString(16)
  })
}
