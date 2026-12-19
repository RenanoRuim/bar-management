import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { Icon } from './Icon'

export interface ActionMenuItem {
  key: string
  label: string
  onSelect: () => void
  disabled?: boolean
}

export interface ActionMenuProps {
  label: string
  items: ActionMenuItem[]
  disabled?: boolean
}

export function ActionMenu({ label, items, disabled }: ActionMenuProps) {
  const [open, setOpen] = useState(false)
  const [coords, setCoords] = useState<{ top: number; right: number }>({
    top: 0,
    right: 12,
  })
  const triggerRef = useRef<HTMLButtonElement>(null)
  const menuRef = useRef<HTMLDivElement>(null)
  const menuId = useId()

  useLayoutEffect(() => {
    if (!open || !triggerRef.current) return

    function updatePosition() {
      const rect = triggerRef.current?.getBoundingClientRect()
      if (!rect) return
      const viewportHeight = window.innerHeight
      const estimatedMenuHeight = items.length * 46 + 12
      const spaceBelow = viewportHeight - rect.bottom
      const top =
        spaceBelow < estimatedMenuHeight && rect.top > estimatedMenuHeight
          ? Math.max(8, rect.top - estimatedMenuHeight - 6)
          : rect.bottom + 6
      const right = Math.max(8, window.innerWidth - rect.right)
      setCoords({ top, right })
    }

    updatePosition()
    window.addEventListener('scroll', updatePosition, true)
    window.addEventListener('resize', updatePosition)
    return () => {
      window.removeEventListener('scroll', updatePosition, true)
      window.removeEventListener('resize', updatePosition)
    }
  }, [open, items.length])

  useEffect(() => {
    if (!open) return

    const firstBtn = menuRef.current?.querySelector<HTMLButtonElement>(
      'button:not([disabled])',
    )
    firstBtn?.focus()

    function handlePointerDown(event: MouseEvent) {
      const target = event.target as Node | null
      if (
        target &&
        !menuRef.current?.contains(target) &&
        !triggerRef.current?.contains(target)
      ) {
        setOpen(false)
      }
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault()
        setOpen(false)
        triggerRef.current?.focus()
      }
    }

    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [open])

  if (items.length === 0) return null

  return (
    <>
      <button
        ref={triggerRef}
        type="button"
        className="button icon action-menu-trigger"
        aria-label={label}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        disabled={disabled}
        onClick={() => setOpen((prev) => !prev)}
      >
        <Icon name="more" size={18} />
      </button>

      {open &&
        createPortal(
          <div
            ref={menuRef}
            id={menuId}
            role="menu"
            aria-label={label}
            className="action-menu-popover"
            style={{ top: `${coords.top}px`, right: `${coords.right}px` }}
          >
            {items.map((item) => (
              <button
                key={item.key}
                type="button"
                role="menuitem"
                className="action-menu-item"
                disabled={item.disabled}
                onClick={() => {
                  setOpen(false)
                  item.onSelect()
                }}
              >
                {item.label}
              </button>
            ))}
          </div>,
          document.body,
        )}
    </>
  )
}
