import { useEffect, useRef } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import { Icon, type IconName } from './Icon'

type NavItem = {
  path: string
  label: string
  icon: IconName
  admin?: boolean
}

const OPERATION_NAV: NavItem[] = [
  { path: '/dashboard', label: 'Visão geral', icon: 'dashboard' },
  { path: '/operacao', label: 'Operação', icon: 'operation' },
  { path: '/estoque', label: 'Estoque', icon: 'stock' },
  { path: '/cardapio', label: 'Cardápio', icon: 'menu' },
]

const ADMIN_NAV: NavItem[] = [
  { path: '/aprovacoes', label: 'Aprovações', icon: 'approvals', admin: true },
  { path: '/equipe', label: 'Equipe', icon: 'team', admin: true },
  { path: '/financeiro', label: 'Financeiro', icon: 'finance', admin: true },
  { path: '/usuarios', label: 'Usuários', icon: 'users', admin: true },
]

interface SidebarProps {
  open: boolean
  onClose: () => void
}

function isItemActive(pathname: string, path: string) {
  return pathname === path || pathname.startsWith(`${path}/`)
}

export function Sidebar({ open, onClose }: SidebarProps) {
  const { user, isAdmin, logout } = useAuth()
  const location = useLocation()
  const closeRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (open) closeRef.current?.focus()
  }, [open])

  const email = user?.email ?? ''
  const role = isAdmin ? 'Admin' : 'Funcionário'
  const adminItems = ADMIN_NAV.filter((item) => !item.admin || isAdmin)

  const renderItem = (item: NavItem) => {
    const active = isItemActive(location.pathname, item.path)
    return (
      <NavLink
        key={item.path}
        to={item.path}
        onClick={onClose}
        className={['sidebar-item', active ? 'sidebar-item-active' : null]
          .filter(Boolean)
          .join(' ')}
        aria-current={active ? 'page' : undefined}
      >
        <Icon name={item.icon} />
        <span className="sidebar-item-label">{item.label}</span>
      </NavLink>
    )
  }

  return (
    <aside
      id="navegacao-principal"
      className={['sidebar', open ? 'is-open' : null].filter(Boolean).join(' ')}
      aria-label="Navegação principal"
    >
      <div className="sidebar-inner">
        <div className="sidebar-brand">
          <span className="brand-mark" aria-hidden="true">
            B
          </span>
          <span className="brand-block">
            <span className="brand-name">Bar Management</span>
            <span className="brand-sub">Painel de operação</span>
          </span>
          <button
            ref={closeRef}
            type="button"
            className="sidebar-close"
            aria-label="Fechar menu de navegação"
            onClick={onClose}
          >
            <Icon name="close" />
          </button>
        </div>

        <nav className="sidebar-nav" aria-label="Módulos">
          {OPERATION_NAV.map(renderItem)}
        </nav>

        {adminItems.length > 0 && (
          <>
            <p className="sidebar-section-label">Administração</p>
            <nav className="sidebar-nav" aria-label="Administração">
              {adminItems.map(renderItem)}
            </nav>
          </>
        )}

        <div className="sidebar-footer">
          <div className="sidebar-user-info">
            <span className="sidebar-user-email">{email}</span>
            <span className="sidebar-user-role">{role}</span>
          </div>
          <button type="button" className="sidebar-signout" onClick={logout}>
            <Icon name="logout" />
            Sair da conta
          </button>
        </div>
      </div>
    </aside>
  )
}
