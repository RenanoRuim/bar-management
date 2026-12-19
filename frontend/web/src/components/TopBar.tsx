import { useAuth } from '../context/AuthContext'
import { Icon } from './Icon'

interface TopBarProps {
  menuOpen: boolean
  onMenuToggle: () => void
}

export function TopBar({ menuOpen, onMenuToggle }: TopBarProps) {
  const { user, isAdmin } = useAuth()
  const role = isAdmin ? 'Admin' : 'Funcionário'
  const email = user?.email ?? ''

  return (
    <header className="topbar">
      <button
        type="button"
        className="topbar-menu"
        aria-label={menuOpen ? 'Fechar menu de navegação' : 'Abrir menu de navegação'}
        aria-expanded={menuOpen}
        aria-controls="navegacao-principal"
        onClick={onMenuToggle}
      >
        <Icon name={menuOpen ? 'close' : 'menuBars'} size={20} />
      </button>
      <div className="topbar-brand">
        <span className="brand-mark" aria-hidden="true">
          B
        </span>
        <span className="brand-name">Bar Management</span>
      </div>
      <div className="topbar-spacer" />
      <div className="topbar-account">
        <span className="account-email">{email}</span>
        <span className="account-role">{role}</span>
      </div>
    </header>
  )
}
