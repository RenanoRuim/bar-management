import type { Product, ProductType } from '../api/products'

export const LOW_STOCK_THRESHOLD = 5

export type ProductCategoryFilter = 'Todas' | ProductType
export type ProductStockFilter = 'all' | 'low' | 'out'

export function normalizeSearchText(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[-_/.,]+/g, ' ')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim()
}

export function matchesSearchQuery(target: string, query: string): boolean {
  const normalizedQuery = normalizeSearchText(query)
  if (!normalizedQuery) return true

  const normalizedTarget = normalizeSearchText(target)
  const tokens = normalizedQuery.split(' ')
  return tokens.every((token) => normalizedTarget.includes(token))
}

export function filterProducts(
  products: Product[],
  options: {
    query?: string
    category?: ProductCategoryFilter
    stockFilter?: ProductStockFilter
  },
): Product[] {
  const { query = '', category = 'Todas', stockFilter = 'all' } = options

  return products.filter((product) => {
    if (category !== 'Todas' && product.type !== category) {
      return false
    }

    if (stockFilter === 'out' && product.quantity > 0) {
      return false
    }

    if (
      stockFilter === 'low' &&
      (product.quantity <= 0 || product.quantity > LOW_STOCK_THRESHOLD)
    ) {
      return false
    }

    if (query.trim()) {
      const searchable = `${product.name} ${product.type ?? ''}`
      if (!matchesSearchQuery(searchable, query)) {
        return false
      }
    }

    return true
  })
}

const SAFE_LOCAL_UPLOAD_PATTERN =
  /^\/uploads\/products\/[a-zA-Z0-9_-]+\.(jpg|jpeg|png|webp)$/i

export function isSafeDisplayImageUrl(
  value: string | null | undefined,
): value is string {
  if (!value) return false
  const trimmed = value.trim()
  if (!trimmed || trimmed.length > 500) return false
  if (SAFE_LOCAL_UPLOAD_PATTERN.test(trimmed)) return true

  try {
    const parsed = new URL(trimmed)
    return parsed.protocol === 'http:' || parsed.protocol === 'https:'
  } catch {
    return false
  }
}
