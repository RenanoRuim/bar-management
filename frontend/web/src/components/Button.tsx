import {
  type ButtonHTMLAttributes,
  forwardRef,
  type ReactNode,
} from 'react'
import { cx } from '../lib/cx'

export type ButtonVariant = 'forest' | 'ghost' | 'outline' | 'danger'
export type ButtonSize = 'small' | 'medium'

interface ButtonProps
  extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant
  size?: ButtonSize
  fullWidth?: boolean
  iconOnly?: boolean
  children?: ReactNode
}

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(
  (
    {
      variant = 'ghost',
      size = 'medium',
      fullWidth,
      iconOnly,
      className,
      disabled,
      type = 'button',
      children,
      ...props
    },
    ref,
  ) => (
    <button
      ref={ref}
      type={type}
      disabled={disabled}
      className={cx(
        'button',
        variant,
        size === 'small' && 'small',
        iconOnly && 'icon',
        fullWidth && 'full',
        className,
      )}
      {...props}
    >
      {children}
    </button>
  ),
)

Button.displayName = 'Button'
