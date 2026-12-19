import { useCallback, useState, type FormEvent } from 'react'
import {
  createEmployee,
  deactivateEmployee,
  getEmployees,
  reactivateEmployee,
  resetEmployeePassword,
  type AuthenticatedUser,
  type EmployeeAccount,
} from '../api/products'
import {
  ActionMenu,
  Alert,
  Badge,
  Button,
  Card,
  ConfirmDialog,
  DataTable,
  Dialog,
  EmptyState,
  FormField,
  Icon,
  LoadingState,
  type DataTableColumn,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import { formatDateTimeSaoPaulo, formatInteger } from '../lib/format'

function accountStatusBadge(account: EmployeeAccount) {
  if (!account.isActive) {
    return <Badge kind="indisponivel">Inativo</Badge>
  }
  if (account.isLockedOut) {
    return <Badge kind="pending">Bloqueado temp.</Badge>
  }
  return <Badge kind="disponivel">Ativo</Badge>
}

export default function UsersPage() {
  const loadEmployees = useCallback(() => getEmployees(), [])
  const employees = useApiResource<EmployeeAccount[]>(loadEmployees, [])

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [created, setCreated] = useState<AuthenticatedUser | null>(null)

  const [deactivateTarget, setDeactivateTarget] =
    useState<EmployeeAccount | null>(null)
  const [resetTarget, setResetTarget] = useState<EmployeeAccount | null>(null)
  const [newPassword, setNewPassword] = useState('')
  const [dialogError, setDialogError] = useState('')

  async function submitCreate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    setNotice('')
    setBusy(true)
    try {
      const user = await createEmployee(email.trim(), password)
      setEmail('')
      setPassword('')
      setCreated(user)
      setNotice(`Conta criada para ${user.email}.`)
      await employees.reload()
    } catch (saveError) {
      setError(
        errorMessage(saveError, 'Não foi possível criar a conta do funcionário.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function confirmDeactivate() {
    if (!deactivateTarget) return
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await deactivateEmployee(deactivateTarget.id)
      const targetEmail = deactivateTarget.email
      setDeactivateTarget(null)
      setNotice(`Acesso de ${targetEmail} inativado.`)
      await employees.reload()
    } catch (actionErr) {
      setError(
        errorMessage(actionErr, 'Não foi possível inativar o funcionário.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function handleReactivate(account: EmployeeAccount) {
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await reactivateEmployee(account.id)
      setNotice(`Acesso de ${account.email} reativado.`)
      await employees.reload()
    } catch (actionErr) {
      setError(
        errorMessage(actionErr, 'Não foi possível reativar o funcionário.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function submitResetPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!resetTarget) return
    if (!newPassword) {
      setDialogError('Informe a nova senha.')
      return
    }
    setBusy(true)
    setDialogError('')
    setError('')
    setNotice('')
    try {
      await resetEmployeePassword(resetTarget.id, newPassword)
      const targetEmail = resetTarget.email
      setResetTarget(null)
      setNewPassword('')
      setNotice(`Senha de ${targetEmail} redefinida com sucesso.`)
      await employees.reload()
    } catch (resetErr) {
      setDialogError(
        errorMessage(resetErr, 'Não foi possível redefinir a senha.'),
      )
    } finally {
      setBusy(false)
    }
  }

  const columns: DataTableColumn<EmployeeAccount>[] = [
    {
      key: 'email',
      header: 'Colaborador',
      cell: (account) => (
        <>
          <span className="cell-title">{account.email}</span>
          <span className="cell-meta">
            {account.roles.join(' · ') || 'Funcionário'}
          </span>
        </>
      ),
    },
    {
      key: 'status',
      header: 'Status',
      cell: (account) => (
        <>
          {accountStatusBadge(account)}
          {account.isActive && account.isLockedOut && account.lockoutEndUtc && (
            <span className="cell-meta">
              Até {formatDateTimeSaoPaulo(account.lockoutEndUtc)}
            </span>
          )}
        </>
      ),
    },
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (account) => (
        <div className="row-actions">
          <Button
            variant="ghost"
            size="small"
            onClick={() => {
              setNewPassword('')
              setDialogError('')
              setResetTarget(account)
            }}
            disabled={busy}
          >
            Redefinir senha
          </Button>
          <ActionMenu
            label={`Mais ações para ${account.email}`}
            disabled={busy}
            items={
              !account.isActive || account.isLockedOut
                ? [
                    {
                      key: 'reactivate',
                      label: 'Reativar acesso',
                      onSelect: () => void handleReactivate(account),
                    },
                  ]
                : [
                    {
                      key: 'deactivate',
                      label: 'Inativar acesso',
                      onSelect: () => setDeactivateTarget(account),
                    },
                  ]
            }
          />
        </div>
      ),
    },
  ]

  return (
    <div>
      <PageHeader
        eyebrow="Usuários"
        title="Contas da equipe"
        intro="Apenas Admin. Gerencie acessos de funcionários, bloqueie ex-colaboradores e redefina senhas."
        actions={
          <Button
            variant="ghost"
            iconOnly
            aria-label="Atualizar contas da equipe"
            title="Atualizar contas da equipe"
            onClick={() => void employees.reload()}
            disabled={employees.loading || busy}
          >
            <Icon name="refresh" />
          </Button>
        }
      />

      {error && <Alert kind="error">{error}</Alert>}
      {notice && <Alert kind="success">{notice}</Alert>}
      {employees.error && <Alert kind="error">{employees.error}</Alert>}

      <div className="page-stack">
        <Card>
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Equipe cadastrada</p>
              <h2 className="panel-title">Funcionários</h2>
            </div>
            <Badge>
              {employees.loading ? '—' : formatInteger(employees.data.length)}
            </Badge>
          </div>
          <div className="panel-body tight">
            {employees.loading ? (
              <div className="panel-body">
                <LoadingState />
              </div>
            ) : (
              <DataTable
                columns={columns}
                rows={employees.data}
                rowKey={(account) => account.id}
                caption="Contas de funcionários cadastradas"
                empty={
                  <EmptyState
                    title="Nenhum funcionário cadastrado"
                    description="Crie a primeira conta de funcionário no formulário abaixo."
                  />
                }
              />
            )}
          </div>
        </Card>

        <div className="section-grid">
          <Card>
            <div className="panel-head">
              <div>
                <p className="panel-kicker">Acesso</p>
                <h2 className="panel-title">Nova conta de funcionário</h2>
              </div>
            </div>

            <form className="panel-body stack-section" onSubmit={submitCreate}>
              <FormField id="conta-email" label="E-mail">
                <input
                  type="email"
                  autoComplete="username"
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                  placeholder="funcionario@estabelecimento.com"
                  required
                />
              </FormField>
              <FormField
                id="conta-senha"
                label="Senha inicial"
                hint="Mínimo de 10 caracteres, com maiúscula, minúscula, número e símbolo."
              >
                <input
                  type="password"
                  autoComplete="new-password"
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                  required
                />
              </FormField>
              <p className="field-hint">
                A senha é definida aqui e o funcionário entra com ela no web e no
                mobile. Compartilhe por um canal seguro.
              </p>
              <Button
                variant="forest"
                type="submit"
                disabled={busy || !email.trim() || !password}
                fullWidth
              >
                {busy ? 'Criando…' : 'Criar conta de funcionário'}
              </Button>
            </form>

            {created && (
              <div className="panel-foot">
                <div>
                  <p className="panel-kicker">Última conta criada</p>
                  <span className="cell-title">{created.email}</span>
                </div>
                <Badge kind="disponivel">Funcionário</Badge>
              </div>
            )}
          </Card>

          <Card>
            <div className="panel-head">
              <div>
                <p className="panel-kicker">Permissões</p>
                <h2 className="panel-title">Papéis da operação</h2>
              </div>
            </div>
            <div className="panel-body">
              <div className="summary-row">
                <div>
                  <span className="cell-title">Admin</span>
                  <span className="cell-meta">
                    Cadastros, aprovações, financeiro e contas
                  </span>
                </div>
                <span className="value">
                  <Badge>Total</Badge>
                </span>
              </div>
              <div className="summary-row">
                <div>
                  <span className="cell-title">Funcionário</span>
                  <span className="cell-meta">
                    Operação de mesas, pedidos e próprio ponto
                  </span>
                </div>
                <span className="value">
                  <Badge>Operação</Badge>
                </span>
              </div>
              <p className="field-hint panel-note">
                Inativar uma conta bloqueia imediatamente novos logins sem
                apagar o histórico de vendas, estoque ou jornada associado ao
                colaborador.
              </p>
            </div>
          </Card>
        </div>
      </div>

      <ConfirmDialog
        open={deactivateTarget !== null}
        title="Inativar conta de funcionário"
        description={
          deactivateTarget
            ? `Bloquear o acesso de ${deactivateTarget.email}? O histórico de operações será preservado, mas novos logins serão recusados até reativação.`
            : ''
        }
        confirmLabel="Inativar conta"
        tone="danger"
        busy={busy}
        onConfirm={() => void confirmDeactivate()}
        onClose={() => setDeactivateTarget(null)}
      />

      {resetTarget && (
        <Dialog
          open
          title="Redefinir senha"
          onClose={busy ? () => undefined : () => setResetTarget(null)}
        >
          <p className="dialog-context">
            Funcionário <strong>{resetTarget.email}</strong>
          </p>
          <form onSubmit={submitResetPassword}>
            <FormField
              id="redefinir-senha-input"
              label="Nova senha"
              hint="Mínimo de 10 caracteres, com maiúscula, minúscula, número e símbolo."
            >
              <input
                type="password"
                autoComplete="new-password"
                value={newPassword}
                onChange={(event) => setNewPassword(event.target.value)}
                disabled={busy}
                required
              />
            </FormField>
            {dialogError && (
              <p className="field-error" role="alert">
                {dialogError}
              </p>
            )}
            <div className="dialog-actions">
              <Button
                variant="ghost"
                onClick={() => setResetTarget(null)}
                disabled={busy}
              >
                Cancelar
              </Button>
              <Button
                variant="forest"
                type="submit"
                disabled={busy || !newPassword}
              >
                {busy ? 'Salvando…' : 'Salvar nova senha'}
              </Button>
            </div>
          </form>
        </Dialog>
      )}
    </div>
  )
}
