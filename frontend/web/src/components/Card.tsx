import { type HTMLAttributes } from 'react'
import { cx } from '../lib/cx'

export interface CardProps extends HTMLAttributes<HTMLDivElement> {
  /**
   * Aplica o respiro interno padrão do card.
   *
   * O padrão é `false` porque as páginas já controlam o padding do conteúdo
   * com um contêiner interno. Ativar os dois resulta em padding duplo.
   */
  padded?: boolean
}

export function Card({
  padded = false,
  className,
  children,
  ...props
}: CardProps) {
  return (
    <div className={cx('card', padded && 'padded', className)} {...props}>
      {children}
    </div>
  )
}
