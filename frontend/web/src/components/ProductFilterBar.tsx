import { productTypes, type ProductType } from '../api/products'
import { formatInteger } from '../lib/format'
import {
  LOW_STOCK_THRESHOLD,
  type ProductCategoryFilter,
  type ProductStockFilter,
} from '../lib/productFilter'

export interface ProductFilterBarProps {
  idPrefix: string
  query: string
  onQueryChange: (next: string) => void
  placeholder?: string
  showCategories?: boolean
  category?: ProductCategoryFilter
  onCategoryChange?: (next: ProductCategoryFilter) => void
  showStockFilter?: boolean
  stockFilter?: ProductStockFilter
  onStockFilterChange?: (next: ProductStockFilter) => void
  totalCount: number
  filteredCount: number
  compact?: boolean
}

const CATEGORY_OPTIONS: readonly ProductCategoryFilter[] = [
  'Todas',
  ...productTypes,
]

const STOCK_OPTIONS: ReadonlyArray<{
  value: ProductStockFilter
  label: string
}> = [
  { value: 'all', label: 'Todos os saldos' },
  { value: 'low', label: `Estoque baixo (≤ ${LOW_STOCK_THRESHOLD})` },
  { value: 'out', label: 'Sem saldo (0)' },
]

export function ProductFilterBar({
  idPrefix,
  query,
  onQueryChange,
  placeholder = 'Buscar produto por nome (ex.: coca, água, porção)…',
  showCategories = false,
  category = 'Todas',
  onCategoryChange,
  showStockFilter = false,
  stockFilter = 'all',
  onStockFilterChange,
  totalCount,
  filteredCount,
  compact = false,
}: ProductFilterBarProps) {
  const hasActiveFilter =
    Boolean(query.trim()) ||
    (showCategories && category !== 'Todas') ||
    (showStockFilter && stockFilter !== 'all')

  function clearFilters() {
    onQueryChange('')
    onCategoryChange?.('Todas')
    onStockFilterChange?.('all')
  }

  return (
    <div className={compact ? 'product-filter-bar is-compact' : 'product-filter-bar'}>
      <div className="product-search-row">
        <div className="product-search-box">
          <label htmlFor={`${idPrefix}-search`} className="sr-only">
            Pesquisar produtos
          </label>
          <input
            id={`${idPrefix}-search`}
            className="input product-search-input"
            type="search"
            value={query}
            onChange={(event) => onQueryChange(event.target.value)}
            placeholder={placeholder}
            autoComplete="off"
          />
          {query && (
            <button
              type="button"
              className="product-search-clear"
              onClick={() => onQueryChange('')}
              aria-label="Limpar busca"
            >
              Limpar
            </button>
          )}
        </div>

        <div className="product-filter-summary" aria-live="polite">
          <span className="mono">
            {hasActiveFilter
              ? `${formatInteger(filteredCount)} de ${formatInteger(totalCount)}`
              : `${formatInteger(totalCount)} ${totalCount === 1 ? 'item' : 'itens'}`}
          </span>
          {hasActiveFilter && (
            <button
              type="button"
              className="product-filter-reset"
              onClick={clearFilters}
            >
              Limpar filtros
            </button>
          )}
        </div>
      </div>

      {(showCategories || showStockFilter) && (
        <div className="product-chip-groups">
          {showCategories && onCategoryChange && (
            <div
              className="product-chip-row"
              role="group"
              aria-label="Filtrar por categoria"
            >
              {CATEGORY_OPTIONS.map((option: ProductCategoryFilter | ProductType) => (
                <button
                  key={option}
                  type="button"
                  className="filter-chip"
                  aria-pressed={category === option}
                  onClick={() => onCategoryChange(option)}
                >
                  {option}
                </button>
              ))}
            </div>
          )}

          {showStockFilter && onStockFilterChange && (
            <div
              className="product-chip-row"
              role="group"
              aria-label="Filtrar por situação de saldo"
            >
              {STOCK_OPTIONS.map((option) => (
                <button
                  key={option.value}
                  type="button"
                  className="filter-chip"
                  aria-pressed={stockFilter === option.value}
                  onClick={() => onStockFilterChange(option.value)}
                >
                  {option.label}
                </button>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  )
}
