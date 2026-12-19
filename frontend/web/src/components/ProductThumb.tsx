import { useState } from 'react'
import type { ProductType, StockSector } from '../api/products'
import { cx } from '../lib/cx'
import { isSafeDisplayImageUrl } from '../lib/productFilter'

export interface ProductThumbProps {
  name: string
  imageUrl?: string | null
  type?: ProductType | null
  sector?: StockSector
  size?: 'sm' | 'md' | 'lg'
}

function getFallbackMeta(
  type: ProductType | null | undefined,
  sector: StockSector | undefined,
  name: string,
): { code: string; toneClass: string } {
  if (type === 'Bebidas') {
    return { code: 'BEB', toneClass: 'is-bebidas' }
  }
  if (type === 'Lanches') {
    return { code: 'LAN', toneClass: 'is-lanches' }
  }
  if (type === 'Doces') {
    return { code: 'DOC', toneClass: 'is-doces' }
  }
  if (sector === 'Cozinha') {
    return { code: 'COZ', toneClass: 'is-cozinha' }
  }
  const initial = name.trim().slice(0, 2).toUpperCase() || 'PR'
  return { code: initial, toneClass: 'is-neutral' }
}

export function ProductThumb({
  name,
  imageUrl,
  type,
  sector,
  size = 'md',
}: ProductThumbProps) {
  const [failedSrc, setFailedSrc] = useState<string | null>(null)
  const safeUrl = isSafeDisplayImageUrl(imageUrl) ? imageUrl.trim() : null
  const showImage = Boolean(safeUrl && failedSrc !== safeUrl)
  const fallback = getFallbackMeta(type, sector, name)

  return (
    <span
      className={cx(
        'product-thumb',
        `size-${size}`,
        !showImage && fallback.toneClass,
      )}
      aria-hidden="true"
    >
      {showImage && safeUrl ? (
        <img
          src={safeUrl}
          alt=""
          loading="lazy"
          decoding="async"
          onError={() => setFailedSrc(safeUrl)}
        />
      ) : (
        <span className="product-thumb-code">{fallback.code}</span>
      )}
    </span>
  )
}
