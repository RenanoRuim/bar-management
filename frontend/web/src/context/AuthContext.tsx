import {
  createContext,
  useCallback,
  useContext,
  useState,
  type ReactNode,
} from 'react'
import {
  login as apiLogin,
  setAccessToken,
  type AuthenticatedUser,
} from '../api/products'

export interface AuthContextType {
  user: AuthenticatedUser | null
  isAuthenticated: boolean
  isAdmin: boolean
  busy: boolean
  error: string
  login: (email: string, password: string) => Promise<void>
  logout: () => void
  clearError: () => void
}

export const AuthContext = createContext<AuthContextType | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthenticatedUser | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const clearError = useCallback(() => setError(''), [])

  const login = useCallback(
    async (email: string, password: string) => {
      setBusy(true)
      setError('')
      try {
        const result = await apiLogin(email.trim(), password)
        setAccessToken(result.accessToken)
        setUser(result.user)
        setError('')
      } catch (loginError) {
        setAccessToken(null)
        setUser(null)
        setError(
          loginError instanceof Error
            ? loginError.message
            : 'Não foi possível entrar.',
        )
        throw loginError
      } finally {
        setBusy(false)
      }
    },
    [],
  )

  const logout = useCallback(() => {
    setAccessToken(null)
    setUser(null)
    setError('')
  }, [])

  const value: AuthContextType = {
    user,
    isAuthenticated: !!user,
    isAdmin: user?.roles.includes('Admin') ?? false,
    busy,
    error,
    login,
    logout,
    clearError,
  }

  return (
    <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
  )
}

export function useAuth(): AuthContextType {
  const ctx = useContext(AuthContext)
  if (!ctx) {
    throw new Error('useAuth deve ser usado dentro de um AuthProvider.')
  }
  return ctx
}
