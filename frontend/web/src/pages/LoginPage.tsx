import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import { Alert, Button } from '../components'

export default function LoginPage() {
  const { login, busy, error, clearError } = useAuth()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [localError, setLocalError] = useState('')

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLocalError('')
    clearError()
    try {
      await login(email, password)
      navigate('/dashboard', { replace: true })
    } catch (loginError) {
      setLocalError(
        loginError instanceof Error
          ? loginError.message
          : 'Não foi possível entrar.',
      )
    }
  }

  const message = localError || error

  return (
    <div className="login-screen">
      <section className="login-brand" aria-label="Bar Management">
        <div className="brand-line">
          <span className="brand-mark" aria-hidden="true">
            B
          </span>
          <span className="brand-block">
            <span className="brand-name">Bar Management</span>
            <span className="brand-sub">Painel de operação</span>
          </span>
        </div>

        <div>
          <p className="brand-headline">O balcão inteiro em uma tela.</p>
          <p className="brand-intro">
            Estoque, mesas, pedidos, cardápio e jornada da equipe com os dados
            reais da operação.
          </p>
        </div>

        <p className="brand-foot">Acesso restrito à equipe</p>
      </section>

      <main className="login-main">
        <div className="login-panel">
          <h1>Entrar</h1>
          <p className="intro">Use sua conta para acessar o painel.</p>

          {message && <Alert kind="error">{message}</Alert>}

          <form className="login-form" onSubmit={submit}>
            <label>
              E-mail
              <input
                type="email"
                autoComplete="username"
                required
                value={email}
                onChange={(event) => setEmail(event.target.value)}
              />
            </label>

            <label>
              Senha
              <input
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={(event) => setPassword(event.target.value)}
              />
            </label>

            <Button
              variant="forest"
              type="submit"
              disabled={busy || !email.trim() || !password}
              fullWidth
            >
              {busy ? 'Entrando…' : 'Entrar'}
            </Button>
          </form>
        </div>
      </main>
    </div>
  )
}
