import { useEffect, useState } from 'react'
import { Outlet } from 'react-router-dom'
import { Sidebar } from './Sidebar'
import { TopBar } from './TopBar'

export function Layout() {
  const [drawerOpen, setDrawerOpen] = useState(false)

  useEffect(() => {
    if (!drawerOpen) return

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') setDrawerOpen(false)
    }

    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [drawerOpen])

  return (
    <div className="app-shell">
      <a className="skip-link" href="#conteudo">
        Ir para o conteúdo
      </a>

      <Sidebar open={drawerOpen} onClose={() => setDrawerOpen(false)} />

      {drawerOpen && (
        <button
          type="button"
          className="sidebar-backdrop"
          aria-label="Fechar menu de navegação"
          onClick={() => setDrawerOpen(false)}
        />
      )}

      <div className="app-body">
        <TopBar
          menuOpen={drawerOpen}
          onMenuToggle={() => setDrawerOpen((open) => !open)}
        />
        <main id="conteudo" className="app-content" tabIndex={-1}>
          <div className="app-content-inner">
            <Outlet />
          </div>
        </main>
      </div>
    </div>
  )
}
