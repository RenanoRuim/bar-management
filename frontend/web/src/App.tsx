import { HashRouter, Navigate, Outlet, Routes, Route } from 'react-router-dom'
import { AuthProvider, useAuth } from './context/AuthContext'
import { Layout } from './components/Layout'
import LoginPage from './pages/LoginPage'
import DashboardPage from './pages/DashboardPage'
import OperationsPage from './pages/OperationsPage'
import StockPage from './pages/StockPage'
import ApprovalsPage from './pages/ApprovalsPage'
import FinancePage from './pages/FinancePage'
import MenuPage from './pages/MenuPage'
import TeamPage from './pages/TeamPage'
import UsersPage from './pages/UsersPage'
import './css/tokens.css'
import './App.css'

function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { isAuthenticated } = useAuth()
  if (!isAuthenticated) return <Navigate to="/login" replace />
  return <>{children}</>
}

function AdminRoute() {
  const { isAuthenticated, isAdmin } = useAuth()
  if (!isAuthenticated) return <Navigate to="/login" replace />
  if (!isAdmin) return <Navigate to="/dashboard" replace />
  return <Outlet />
}

export default function App() {
  return (
    <AuthProvider>
      <HashRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/" element={<Navigate to="/dashboard" replace />} />
          <Route element={<ProtectedRoute><Layout /></ProtectedRoute>}>
            <Route path="dashboard" element={<DashboardPage />} />
            <Route path="operacao" element={<OperationsPage />} />
            <Route path="estoque" element={<StockPage />} />
            <Route path="cardapio" element={<MenuPage />} />
            <Route element={<AdminRoute />}>
              <Route path="aprovacoes" element={<ApprovalsPage />} />
              <Route path="equipe" element={<TeamPage />} />
              <Route path="financeiro" element={<FinancePage />} />
              <Route path="usuarios" element={<UsersPage />} />
            </Route>
          </Route>
          <Route path="*" element={<Navigate to="/dashboard" replace />} />
        </Routes>
      </HashRouter>
    </AuthProvider>
  )
}
