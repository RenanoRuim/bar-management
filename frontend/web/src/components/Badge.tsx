import { type HTMLAttributes, type ReactNode } from 'react'
import { cx } from '../lib/cx'

export type BadgeKind =
  | 'pending'
  | 'validada'
  | 'devolvida'
  | 'vencido'
  | 'aberto'
  | 'fechado'
  | 'corrigido'
  | 'disponivel'
  | 'indisponivel'
  | 'neutral'

export interface BadgeProps extends HTMLAttributes<HTMLSpanElement> {
  kind?: BadgeKind
  children?: ReactNode
}

export function Badge({ kind, className, children, ...props }: BadgeProps) {
  return (
    <span className={cx('badge', kind, className)} {...props}>
      {children}
    </span>
  )
}
