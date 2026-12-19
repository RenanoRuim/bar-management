import { useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { Image } from 'expo-image';
import {
  productTypes,
  resolveProductImageUrl,
  type Product,
  type ProductType,
  type StockSector,
} from '@/api/products';
import { colors, monoFont, radius, space } from './theme';

export const LOW_STOCK_THRESHOLD = 5;

export type ProductCategoryFilter = 'Todas' | ProductType;
export type ProductStockFilter = 'all' | 'low' | 'out';

export function normalizeSearchText(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[-_/.,]+/g, ' ')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim();
}

export function matchesSearchQuery(target: string, query: string): boolean {
  const normalizedQuery = normalizeSearchText(query);
  if (!normalizedQuery) return true;

  const normalizedTarget = normalizeSearchText(target);
  const tokens = normalizedQuery.split(' ');
  return tokens.every((token) => normalizedTarget.includes(token));
}

export function filterProducts(
  products: Product[],
  options: {
    query?: string;
    category?: ProductCategoryFilter;
    stockFilter?: ProductStockFilter;
  },
): Product[] {
  const { query = '', category = 'Todas', stockFilter = 'all' } = options;

  return products.filter((product) => {
    if (category !== 'Todas' && product.type !== category) {
      return false;
    }

    if (stockFilter === 'out' && product.quantity > 0) {
      return false;
    }

    if (
      stockFilter === 'low' &&
      (product.quantity <= 0 || product.quantity > LOW_STOCK_THRESHOLD)
    ) {
      return false;
    }

    if (query.trim()) {
      const searchable = `${product.name} ${product.type ?? ''}`;
      if (!matchesSearchQuery(searchable, query)) {
        return false;
      }
    }

    return true;
  });
}

function getFallbackStyle(
  type: ProductType | null | undefined,
  sector: StockSector | undefined,
  name: string,
): { code: string; bg: string; border: string; fg: string } {
  if (type === 'Bebidas') {
    return {
      code: 'BEB',
      bg: colors.copperSurface,
      border: colors.copperBright,
      fg: colors.copperStrong,
    };
  }
  if (type === 'Lanches') {
    return {
      code: 'LAN',
      bg: colors.amberSurface,
      border: colors.amber,
      fg: colors.amber,
    };
  }
  if (type === 'Doces') {
    return {
      code: 'DOC',
      bg: colors.successSurface,
      border: colors.success,
      fg: colors.success,
    };
  }
  if (sector === 'Cozinha') {
    return {
      code: 'COZ',
      bg: colors.surfaceMuted,
      border: colors.line,
      fg: colors.inkSoft,
    };
  }
  const initial = name.trim().slice(0, 2).toUpperCase() || 'PR';
  return {
    code: initial,
    bg: colors.surfaceMuted,
    border: colors.line,
    fg: colors.muted,
  };
}

export function ProductThumb({
  name,
  imageUrl,
  type,
  sector,
  size = 'md',
}: {
  name: string;
  imageUrl?: string | null;
  type?: ProductType | null;
  sector?: StockSector;
  size?: 'sm' | 'md' | 'lg';
}) {
  const [failedUri, setFailedUri] = useState<string | null>(null);
  const resolvedUri = resolveProductImageUrl(imageUrl);
  const showImage = Boolean(resolvedUri && failedUri !== resolvedUri);
  const fallback = getFallbackStyle(type, sector, name);
  const dimension = size === 'sm' ? 38 : size === 'lg' ? 54 : 44;

  return (
    <View
      style={[
        styles.thumb,
        {
          width: dimension,
          height: dimension,
          backgroundColor: showImage ? colors.surfaceMuted : fallback.bg,
          borderColor: showImage ? colors.line : fallback.border,
        },
      ]}
    >
      {showImage && resolvedUri ? (
        <Image
          source={{ uri: resolvedUri }}
          style={styles.thumbImage}
          contentFit="cover"
          transition={140}
          cachePolicy="memory-disk"
          onError={() => setFailedUri(resolvedUri)}
        />
      ) : (
        <Text style={[styles.thumbCode, { color: fallback.fg }]}>
          {fallback.code}
        </Text>
      )}
    </View>
  );
}

const CATEGORY_OPTIONS: readonly ProductCategoryFilter[] = [
  'Todas',
  ...productTypes,
];

const STOCK_OPTIONS: readonly {
  value: ProductStockFilter;
  label: string;
}[] = [
  { value: 'all', label: 'Todos' },
  { value: 'low', label: `Baixo (≤ ${LOW_STOCK_THRESHOLD})` },
  { value: 'out', label: 'Sem saldo (0)' },
];

export function ProductFilterControls({
  query,
  onQueryChange,
  placeholder = 'Buscar produto por nome…',
  showCategories = false,
  category = 'Todas',
  onCategoryChange,
  showStockFilter = false,
  stockFilter = 'all',
  onStockFilterChange,
  totalCount,
  filteredCount,
}: {
  query: string;
  onQueryChange: (next: string) => void;
  placeholder?: string;
  showCategories?: boolean;
  category?: ProductCategoryFilter;
  onCategoryChange?: (next: ProductCategoryFilter) => void;
  showStockFilter?: boolean;
  stockFilter?: ProductStockFilter;
  onStockFilterChange?: (next: ProductStockFilter) => void;
  totalCount: number;
  filteredCount: number;
}) {
  const hasActiveFilter =
    Boolean(query.trim()) ||
    (showCategories && category !== 'Todas') ||
    (showStockFilter && stockFilter !== 'all');

  function clearAll() {
    onQueryChange('');
    onCategoryChange?.('Todas');
    onStockFilterChange?.('all');
  }

  return (
    <View style={styles.filterWrap}>
      <View style={styles.searchBox}>
        <TextInput
          style={styles.searchInput}
          value={query}
          onChangeText={onQueryChange}
          placeholder={placeholder}
          placeholderTextColor={colors.muted}
          autoCapitalize="none"
          autoCorrect={false}
          accessibilityLabel={placeholder}
        />
        {query.length > 0 ? (
          <Pressable
            onPress={() => onQueryChange('')}
            accessibilityRole="button"
            accessibilityLabel="Limpar busca"
            style={styles.clearBtn}
          >
            <Text style={styles.clearBtnText}>Limpar</Text>
          </Pressable>
        ) : null}
      </View>

      {showCategories && onCategoryChange ? (
        <View style={styles.chipRow}>
          {CATEGORY_OPTIONS.map((option) => {
            const selected = category === option;
            return (
              <Pressable
                key={option}
                onPress={() => onCategoryChange(option)}
                accessibilityRole="button"
                accessibilityState={{ selected }}
                style={[styles.chip, selected && styles.chipActive]}
              >
                <Text
                  style={[styles.chipText, selected && styles.chipTextActive]}
                >
                  {option}
                </Text>
              </Pressable>
            );
          })}
        </View>
      ) : null}

      {showStockFilter && onStockFilterChange ? (
        <View style={styles.chipRow}>
          {STOCK_OPTIONS.map((option) => {
            const selected = stockFilter === option.value;
            return (
              <Pressable
                key={option.value}
                onPress={() => onStockFilterChange(option.value)}
                accessibilityRole="button"
                accessibilityState={{ selected }}
                style={[styles.chip, selected && styles.chipActive]}
              >
                <Text
                  style={[styles.chipText, selected && styles.chipTextActive]}
                >
                  {option.label}
                </Text>
              </Pressable>
            );
          })}
        </View>
      ) : null}

      <View style={styles.summaryRow}>
        <Text style={styles.summaryText}>
          {hasActiveFilter
            ? `Exibindo ${filteredCount} de ${totalCount}`
            : `${totalCount} ${totalCount === 1 ? 'item' : 'itens'}`}
        </Text>
        {hasActiveFilter ? (
          <Pressable
            onPress={clearAll}
            accessibilityRole="button"
            accessibilityLabel="Limpar filtros"
          >
            <Text style={styles.resetLink}>Limpar filtros</Text>
          </Pressable>
        ) : null}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  thumb: {
    borderRadius: radius.sm,
    borderWidth: 1,
    alignItems: 'center',
    justifyContent: 'center',
    overflow: 'hidden',
  },
  thumbImage: {
    width: '100%',
    height: '100%',
  },
  thumbCode: {
    fontFamily: monoFont,
    fontSize: 10,
    fontWeight: '700',
    letterSpacing: 0.8,
  },
  filterWrap: {
    gap: space.sm,
    paddingBottom: space.md,
    marginBottom: space.xs,
    borderBottomWidth: 1,
    borderBottomColor: colors.lineSoft,
  },
  searchBox: {
    flexDirection: 'row',
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceRaised,
    paddingLeft: space.md,
    paddingRight: space.xs,
    minHeight: 44,
  },
  searchInput: {
    flex: 1,
    color: colors.ink,
    fontSize: 14,
    paddingVertical: space.sm,
  },
  clearBtn: {
    minHeight: 34,
    justifyContent: 'center',
    paddingHorizontal: space.sm,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceMuted,
  },
  clearBtnText: {
    color: colors.inkSoft,
    fontSize: 12,
    fontWeight: '600',
  },
  chipRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 6,
  },
  chip: {
    minHeight: 34,
    justifyContent: 'center',
    paddingHorizontal: space.md,
    borderRadius: radius.pill,
    borderWidth: 1,
    borderColor: colors.line,
    backgroundColor: colors.surfaceRaised,
  },
  chipActive: {
    borderColor: colors.copper,
    backgroundColor: colors.copperSurface,
  },
  chipText: {
    color: colors.inkSoft,
    fontSize: 12,
    fontWeight: '600',
  },
  chipTextActive: {
    color: colors.copperStrong,
  },
  summaryRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  summaryText: {
    color: colors.muted,
    fontFamily: monoFont,
    fontSize: 11,
  },
  resetLink: {
    color: colors.copperStrong,
    fontSize: 12,
    fontWeight: '700',
    textDecorationLine: 'underline',
  },
});
