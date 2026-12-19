import { Platform } from 'react-native';
import Constants from 'expo-constants';
import * as Crypto from 'expo-crypto';
import * as SecureStore from 'expo-secure-store';
import {
  AUTH_REQUIRED_OUTBOX_ERROR,
  addWorkOutboxItem,
  cacheCatalog,
  initializeOfflineDatabase,
  listWorkOutbox,
  readCatalogCache,
  resetAuthFailedOutboxItems,
  resolveOutboxItem,
  retryOutboxItem,
  updateOutboxItem,
  createDraftOrder,
} from '@/offline/outbox';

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

export type DailyMenuStatus = 'Rascunho' | 'Publicado';

export type DailyMenuItem = {
  id: string;
  dishId: string;
  dishName: string;
  price: number;
  displayOrder: number;
  isAvailable: boolean;
};

export type DailyMenu = {
  id: string;
  menuDate: string;
  status: DailyMenuStatus;
  createdAtUtc: string;
  createdByUserId: string;
  publishedAtUtc: string | null;
  publishedByUserId: string | null;
  items: DailyMenuItem[];
};

export type WorkInterval = {
  id: string;
  operationId: string;
  startedAtUtc: string;
  endedAtUtc: string | null;
  endOperationId: string | null;
  breakMinutes: number;
};

export type WorkShiftCorrection = {
  id: string;
  intervalId: string | null;
  fieldName: string;
  previousValue: string | null;
  newValue: string | null;
  correctedByUserId: string;
  reason: string;
  operationId: string;
  createdAtUtc: string;
};

export type WorkShift = {
  id: string;
  employeeUserId: string;
  employeeEmail?: string | null;
  operationId: string;
  startedAtUtc: string;
  endedAtUtc: string | null;
  endOperationId: string | null;
  status: 'Aberto' | 'Fechado' | 'Corrigido';
  grossMinutes: number;
  breakMinutes: number;
  netMinutes: number;
  intervals: WorkInterval[];
  corrections: WorkShiftCorrection[];
};

const API_URL_OVERRIDE_KEY = 'bar-management-api-url-override';

function extractDevHost(): string | null {
  const hostUri =
    Constants.expoConfig?.hostUri ??
    (Constants as unknown as {
      manifest2?: { extra?: { expoGo?: { debuggerHost?: string } } };
    }).manifest2?.extra?.expoGo?.debuggerHost;

  if (!hostUri) return null;
  const host = hostUri.split(':')[0]?.trim();
  if (!host) return null;
  return host;
}

function resolveDefaultApiBaseUrl(): string {
  const configured = process.env.EXPO_PUBLIC_API_URL?.trim();
  if (configured) {
    return configured.replace(/\/+$/, '');
  }

  if (Platform.OS !== 'web') {
    const devHost = extractDevHost();
    if (devHost && devHost !== 'localhost' && devHost !== '127.0.0.1') {
      return `http://${devHost}:5080/api`;
    }
    if (Platform.OS === 'android') {
      return 'http://10.0.2.2:5080/api';
    }
  }

  return 'http://localhost:5080/api';
}

const defaultApiBaseUrl = resolveDefaultApiBaseUrl();
let apiBaseUrl = defaultApiBaseUrl;
let accessToken: string | null = null;
let unauthorizedListener: (() => void) | null = null;

const catalogCacheFallbacks: {
  Bar: string | null;
  Cozinha: string | null;
  dish: string | null;
} = {
  Bar: null,
  Cozinha: null,
  dish: null,
};

export function getActiveCatalogCacheFallback(): {
  Bar: string | null;
  Cozinha: string | null;
  dish: string | null;
} {
  return { ...catalogCacheFallbacks };
}

export function getApiBaseUrl(): string {
  return apiBaseUrl;
}

const SAFE_LOCAL_UPLOAD_PATTERN =
  /^\/uploads\/products\/[a-zA-Z0-9_-]+\.(jpg|jpeg|png|webp)$/i;

export function isValidProductImageInput(rawUrl: string): boolean {
  const trimmed = rawUrl.trim();
  if (!trimmed) return true;
  if (trimmed.length > 500) return false;
  if (SAFE_LOCAL_UPLOAD_PATTERN.test(trimmed)) return true;
  return /^https?:\/\/[^\s]+$/i.test(trimmed);
}

export function resolveProductImageUrl(
  imageUrl: string | null | undefined,
): string | null {
  if (!imageUrl) return null;
  const trimmed = imageUrl.trim();
  if (!trimmed || trimmed.length > 500) return null;

  if (SAFE_LOCAL_UPLOAD_PATTERN.test(trimmed)) {
    const origin = apiBaseUrl.replace(/\/api$/i, '');
    return `${origin}${trimmed}`;
  }

  if (/^https?:\/\/[^\s]+$/i.test(trimmed)) {
    return trimmed;
  }

  return null;
}

export function getDefaultApiBaseUrl(): string {
  return defaultApiBaseUrl;
}

export function normalizeApiBaseUrl(rawUrl: string): string {
  const trimmed = rawUrl.trim().replace(/\/+$/, '');
  if (!/^https?:\/\/.+/i.test(trimmed)) {
    throw new Error('Informe uma URL válida iniciando com http:// ou https://');
  }
  return trimmed.endsWith('/api') ? trimmed : `${trimmed}/api`;
}

export async function loadSavedApiBaseUrl(): Promise<string> {
  if (Platform.OS === 'web') return apiBaseUrl;
  try {
    const saved = await SecureStore.getItemAsync(API_URL_OVERRIDE_KEY);
    if (saved) {
      apiBaseUrl = saved.replace(/\/+$/, '');
    }
  } catch {
    // Keep default URL if SecureStore is unavailable.
  }
  return apiBaseUrl;
}

export async function setCustomApiBaseUrl(rawUrl: string): Promise<string> {
  const normalized = normalizeApiBaseUrl(rawUrl);
  apiBaseUrl = normalized;
  if (Platform.OS !== 'web') {
    await SecureStore.setItemAsync(API_URL_OVERRIDE_KEY, normalized);
  }
  return normalized;
}

export async function resetCustomApiBaseUrl(): Promise<string> {
  apiBaseUrl = defaultApiBaseUrl;
  if (Platform.OS !== 'web') {
    await SecureStore.deleteItemAsync(API_URL_OVERRIDE_KEY);
  }
  return apiBaseUrl;
}

export function setUnauthorizedListener(listener: (() => void) | null): void {
  unauthorizedListener = listener;
}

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
      `Não foi possível conectar ao servidor (${apiBaseUrl}). Verifique sua conexão e tente novamente.`,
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

    if (response.status === 401 && path !== '/auth/login') {
      await clearAccessToken();
      unauthorizedListener?.();
    }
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

export async function reauthenticate(
  currentUser: AuthenticatedUser,
  password: string,
): Promise<{
  user: AuthenticatedUser;
  syncResult: { synchronized: number; attention: number; pending: number };
}> {
  const result = await login(currentUser.email, password);
  if (result.user.id !== currentUser.id) {
    await clearAccessToken();
    throw new Error(
      'Use a mesma conta proprietária da sessão para sincronizar ações pendentes.',
    );
  }
  await storeAccessToken(result.accessToken);
  await initializeOfflineDatabase();
  await resetAuthFailedOutboxItems(result.user.id);
  const syncResult = await syncWorkOutbox(result.user);
  return { user: result.user, syncResult };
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

export function deactivateTable(tableId: string): Promise<void> {
  return request<void>(`/tables/${tableId}`, { method: 'DELETE' });
}

export function getActiveOrders(tableId: string): Promise<DiningOrder[]> {
  return request<DiningOrder[]>(`/tables/${tableId}/orders`);
}

export function getMenuDishes(): Promise<MenuDish[]> {
  return request<MenuDish[]>('/menu/dishes').then(async (dishes) => {
    catalogCacheFallbacks.dish = null;
    await initializeOfflineDatabase();
    await cacheCatalog('dish', dishes);
    return dishes;
  }).catch(async (error) => {
    await initializeOfflineDatabase();
    const cached = await readCatalogCache('dish');
    if (cached.length > 0) {
      catalogCacheFallbacks.dish =
        cached[0]?.cachedAtUtc ?? new Date().toISOString();
      return cached.map((entry) => JSON.parse(entry.json) as MenuDish);
    }
    throw error;
  });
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

export function saveDailyMenu(
  date: string,
  items: {
    dishId: string;
    displayOrder: number;
    isAvailable: boolean;
    price?: number;
  }[],
): Promise<DailyMenu> {
  return request<DailyMenu>(`/daily-menus/${date}`, {
    method: 'PUT',
    body: JSON.stringify({ menuDate: date, items }),
  });
}

export function publishDailyMenu(date: string): Promise<DailyMenu> {
  return request<DailyMenu>(`/daily-menus/${date}/publish`, {
    method: 'POST',
  });
}

export function copyDailyMenu(sourceDate: string, targetDate: string): Promise<DailyMenu> {
  return request<DailyMenu>('/daily-menus/copy', {
    method: 'POST',
    body: JSON.stringify({ sourceDate, targetDate }),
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

export function getTodayDailyMenu(): Promise<DailyMenu> {
  return request<DailyMenu>('/daily-menus/today');
}

export function getDailyMenu(date: string): Promise<DailyMenu> {
  return request<DailyMenu>(`/daily-menus/${date}`);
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
  );
}

export async function getOpenWorkShift(): Promise<WorkShift | null> {
  const shift = await request<WorkShift | null | undefined>('/work-hours/me/open');
  return shift ?? null;
}

export function markWorkShift(
  action: 'start' | 'end',
  user?: AuthenticatedUser,
): Promise<WorkShift> {
  const operationId = createOperationId();
  const atUtc = new Date().toISOString();
  return request<WorkShift>(`/work-hours/me/shift/${action}`, {
    method: 'POST',
    body: JSON.stringify({ operationId, atUtc }),
  }).catch(async (error) => {
    if (error instanceof ApiError) throw error;
    if (!user) throw error;
    await initializeOfflineDatabase();
    await addWorkOutboxItem(
      operationId,
      user,
      action === 'start' ? 'work_shift_start' : 'work_shift_end',
      { atUtc },
    );
    throw new ApiError(
      'Ação salva na fila offline e será sincronizada ao voltar a conexão.',
      0,
    );
  });
}

export function markWorkInterval(
  action: 'start' | 'end',
): Promise<WorkShift> {
  return request<WorkShift>(`/work-hours/me/interval/${action}`, {
    method: 'POST',
    body: JSON.stringify({ operationId: createOperationId() }),
  });
}

export function getMyWorkHours(
  startUtc: string,
  endUtc: string,
): Promise<WorkShift[]> {
  const params = new URLSearchParams({ start: startUtc, end: endUtc });
  return request<WorkShift[]>(`/work-hours/me?${params.toString()}`);
}

export async function syncWorkOutbox(
  user: AuthenticatedUser,
): Promise<{ synchronized: number; attention: number; pending: number }> {
  await initializeOfflineDatabase();
  if (accessToken) {
    await resetAuthFailedOutboxItems(user.id);
  }
  const items = await listWorkOutbox();
  let synchronized = 0;
  let attention = 0;
  let pending = 0;

  for (const item of items) {
    if (item.status === 'sincronizada' || item.status === 'resolvida') continue;
    if (item.status === 'precisa_atencao') continue;
    if (item.userId !== user.id) continue;

    await updateOutboxItem(item.operationId, 'sincronizando', null);
    const action = item.type === 'work_shift_start'
      ? 'start'
      : 'end';
    try {
      const payload = JSON.parse(item.payloadJson) as { atUtc?: string };
      await request<WorkShift>(`/work-hours/me/shift/${action}`, {
        method: 'POST',
        body: JSON.stringify({
          operationId: item.operationId,
          atUtc: payload.atUtc,
        }),
      });
      await updateOutboxItem(
        item.operationId,
        'sincronizada',
        null,
        null,
      );
      synchronized += 1;
    } catch (error) {
      if (!(error instanceof ApiError)) {
        await updateOutboxItem(
          item.operationId,
          'pendente',
          error instanceof Error ? error.message : 'Sem conexão.',
        );
        pending += 1;
      } else if (error instanceof ApiError &&
        (error.status === 401 || error.status === 403)) {
        await updateOutboxItem(
          item.operationId,
          'precisa_atencao',
          error.status === 401
            ? AUTH_REQUIRED_OUTBOX_ERROR
            : 'A conta não possui autorização para esta operação.',
        );
        attention += 1;
      } else {
        await updateOutboxItem(
          item.operationId,
          'precisa_atencao',
          error instanceof Error
            ? error.message
            : 'Erro permanente do servidor.',
        );
        attention += 1;
      }
    }
  }

  return { synchronized, attention, pending };
}

export async function retryWorkOutboxItem(
  operationId: string,
  user: AuthenticatedUser,
): Promise<void> {
  await initializeOfflineDatabase();
  await retryOutboxItem(operationId, user.id);
}

export async function resolveWorkOutboxItem(
  operationId: string,
  user: AuthenticatedUser,
): Promise<void> {
  await initializeOfflineDatabase();
  await resolveOutboxItem(operationId, user.id);
}

export async function getWorkOutboxStatus() {
  await initializeOfflineDatabase();
  return listWorkOutbox();
}

export async function getCatalogCacheStatus(): Promise<{
  product: string | null;
  dish: string | null;
}> {
  await initializeOfflineDatabase();
  const products = await readCatalogCache('product');
  const dishes = await readCatalogCache('dish');
  return {
    product: products[0]?.cachedAtUtc ?? null,
    dish: dishes[0]?.cachedAtUtc ?? null,
  };
}

export async function createOfflineDraftOrder(
  user: AuthenticatedUser,
  tableId: string,
  payload: Record<string, unknown>,
) {
  await initializeOfflineDatabase();
  return createDraftOrder(user, tableId, payload);
}

export function getProducts(): Promise<Product[]> {
  return request<Product[]>('/products')
}

export function getSectorProducts(sector: StockSector): Promise<Product[]> {
  return request<Product[]>(`/stock/${sector}/products`).then(async (products) => {
    catalogCacheFallbacks[sector] = null;
    await initializeOfflineDatabase();
    await cacheCatalog('product', products);
    return products;
  }).catch(async (error) => {
    await initializeOfflineDatabase();
    const cached = await readCatalogCache('product');
    if (cached.length > 0) {
      const sectorEntries = cached
        .map((entry) => ({
          cachedAtUtc: entry.cachedAtUtc,
          product: JSON.parse(entry.json) as Product,
        }))
        .filter((entry) => entry.product.sector === sector);
      if (sectorEntries.length > 0) {
        catalogCacheFallbacks[sector] =
          sectorEntries[0]?.cachedAtUtc ?? new Date().toISOString();
        return sectorEntries.map((entry) => entry.product);
      }
    }
    throw error;
  });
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
  product: {
    name: string;
    quantity: number;
    salePrice?: number | null;
    type?: ProductType | null;
    imageUrl?: string | null;
  },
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
  return Crypto.randomUUID();
}
