import { type HTMLAttributes } from 'react'
import { cx } from '../lib/cx'

export type AlertKind = 'error' | 'success' | 'warning'

export interface AlertProps extends HTMLAttributes<HTMLDivElement> {
  kind?: AlertKind
}

export function Alert({
  kind = 'error',
  className,
  children,
  ...props
}: AlertProps) {
  return (
    <div
      className={cx('alert', kind, className)}
      role={kind === 'error' ? 'alert' : 'status'}
      {...props}
    >
      {children}
    </div>
  )
}
