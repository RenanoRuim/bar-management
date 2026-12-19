import {
  useCallback,
  useState,
  type FormEvent,
} from 'react'
import {
  cancelFinanceEntry,
  createFinanceCategory,
  createPayable,
  deactivateFinanceCategory,
  estornarFinancePayment,
  getFinanceCategories,
  getFinanceDashboard,
  getFinanceEntries,
  registerFinancePayment,
  updateFinanceCategory,
  type FinanceDashboard,
  type FinancialCategory,
  type FinancialCategoryKind,
  type FinancialEntry,
  type PaymentMethod,
} from '../api/products'
import {
  Alert,
  Badge,
  Button,
  Card,
  ConfirmDialog,
  Dialog,
  EmptyState,
  FormField,
  Icon,
  LoadingState,
  ReasonDialog,
  StatCard,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import {
  addDaysToDateInput,
  formatBRL,
  formatDateSaoPaulo,
  formatDateTimeSaoPaulo,
  formatInteger,
  saoPauloDateInput,
  saoPauloDateStartUtc,
  saoPauloMonthInputRange,
} from '../lib/format'

interface FinanceData {
  entries: FinancialEntry[]
  categories: FinancialCategory[]
}

const EMPTY_FINANCE_DATA: FinanceData = { entries: [], categories: [] }

const PAYMENT_METHODS: Array<{ value: PaymentMethod; label: string }> = [
  { value: 'Dinheiro', label: 'Dinheiro' },
  { value: 'PIX', label: 'PIX' },
  { value: 'CartaoDebito', label: 'Cartão débito' },
  { value: 'CartaoCredito', label: 'Cartão crédito' },
]

const EXPENSE_CATEGORY_PRESETS = [
  'Bebidas e Chopp',
  'Insumos Cozinha',
  'Aluguel, Luz e Água',
  'Equipe e Diárias',
  'Gás, Gelo e Limpeza',
  'Manutenção e Embalagens',
] as const

function methodLabel(method: PaymentMethod): string {
  return PAYMENT_METHODS.find((item) => item.value === method)?.label ?? method
}

function entryStatusKind(status: FinancialEntry['status']) {
  if (status === 'Pago') return 'validada' as const
  if (status === 'Vencido') return 'vencido' as const
  if (status === 'Cancelado') return 'fechado' as const
  return 'pending' as const
}

function formatDeltaPercent(current: number, previous: number): {
  label: string
  direction: 'up' | 'down' | 'flat'
} {
  if (previous <= 0) {
    if (current > 0) return { label: 'Novo no período', direction: 'up' }
    return { label: '0%', direction: 'flat' }
  }
  const pct = ((current - previous) / previous) * 100
  const formatted = new Intl.NumberFormat('pt-BR', {
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
    signDisplay: 'exceptZero',
  }).format(pct)
  return {
    label: `${formatted}%`,
    direction: pct > 0.05 ? 'up' : pct < -0.05 ? 'down' : 'flat',
  }
}

type ReasonAction =
  | { kind: 'cancel'; entry: FinancialEntry }
  | { kind: 'estorno'; entry: FinancialEntry; paymentId: string }

export default function FinancePage() {
  const [kind, setKind] = useState<'Receber' | 'Pagar'>('Receber')
  const [notice, setNotice] = useState('')
  const [rangeError, setRangeError] = useState('')
  const [rangeInput, setRangeInput] = useState(() => saoPauloMonthInputRange())
  const [appliedRange, setAppliedRange] = useState(() => saoPauloMonthInputRange())
  const [payableOpen, setPayableOpen] = useState(false)
  const [categoriesOpen, setCategoriesOpen] = useState(false)
  const [paymentTarget, setPaymentTarget] = useState<FinancialEntry | null>(null)
  const [reasonAction, setReasonAction] = useState<ReasonAction | null>(null)
  const [reasonBusy, setReasonBusy] = useState(false)
  const [reasonError, setReasonError] = useState('')

  const load = useCallback(async (): Promise<FinanceData> => {
    const [entries, categories] = await Promise.all([
      getFinanceEntries(),
      getFinanceCategories(),
    ])
    return { entries, categories }
  }, [])

  const resource = useApiResource(load, EMPTY_FINANCE_DATA)
  const entries = resource.data.entries.filter((entry) => entry.kind === kind)
  const expenseCategories = resource.data.categories.filter(
    (category) => category.kind === 'Despesa' && category.isActive,
  )

  const loadDashboard = useCallback(
    () =>
      getFinanceDashboard(
        saoPauloDateStartUtc(appliedRange.start),
        saoPauloDateStartUtc(addDaysToDateInput(appliedRange.end, 1)),
      ),
    [appliedRange.start, appliedRange.end],
  )

  const dashboard = useApiResource<FinanceDashboard | null>(
    loadDashboard,
    null,
  )

  async function refreshAll() {
    await Promise.all([resource.reload(), dashboard.reload()])
  }

  function applyRange() {
    if (!rangeInput.start || !rangeInput.end) {
      setRangeError('Informe a data inicial e final do relatório.')
      return
    }
    if (rangeInput.end < rangeInput.start) {
      setRangeError('A data final precisa ser igual ou posterior à inicial.')
      return
    }
    setRangeError('')
    if (
      rangeInput.start === appliedRange.start &&
      rangeInput.end === appliedRange.end
    ) {
      void dashboard.reload()
      return
    }
    setAppliedRange(rangeInput)
  }

  async function createPayableEntry(payload: {
    categoryId: string
    description: string
    amount: number
    dueDateUtc: string
    supplier?: string
  }) {
    await createPayable({
      ...payload,
      competenceDateUtc: new Date().toISOString(),
    })
    setNotice('Conta a pagar criada.')
    await refreshAll()
  }

  async function registerPayment(
    entry: FinancialEntry,
    amount: number,
    method: PaymentMethod,
    note?: string,
  ) {
    await registerFinancePayment(
      entry.id,
      amount,
      method,
      new Date().toISOString(),
      note,
    )
    setNotice(`Pagamento registrado em ${entry.description}.`)
    await refreshAll()
  }

  function openReason(action: ReasonAction) {
    setReasonError('')
    setNotice('')
    setReasonAction(action)
  }

  async function confirmReason(reason: string) {
    if (!reasonAction) return
    setReasonBusy(true)
    setReasonError('')
    try {
      if (reasonAction.kind === 'cancel') {
        await cancelFinanceEntry(reasonAction.entry.id, reason)
        setNotice(
          `Lançamento ${reasonAction.entry.description} cancelado; o histórico foi preservado.`,
        )
      } else {
        await estornarFinancePayment(reasonAction.paymentId, reason)
        setNotice(
          `Pagamento de ${reasonAction.entry.description} estornado.`,
        )
      }
      setReasonAction(null)
      await refreshAll()
    } catch (cause) {
      setReasonError(
        errorMessage(cause, 'Não foi possível concluir a operação.'),
      )
    } finally {
      setReasonBusy(false)
    }
  }

  const report = dashboard.data
  const breakdowns = report
    ? [
        {
          title: 'Receitas por categoria',
          tone: 'success' as const,
          groups: report.receivablesByCategory,
        },
        {
          title: 'Despesas por categoria',
          tone: 'copper' as const,
          groups: report.payablesByCategory,
        },
        {
          title: 'Entradas por forma de pagamento',
          tone: 'success' as const,
          groups: report.cashInflowsByMethod,
        },
        {
          title: 'Saídas por forma de pagamento',
          tone: 'copper' as const,
          groups: report.cashOutflowsByMethod,
        },
      ].filter((item) => item.groups.length > 0)
    : []

  return (
    <div>
      <PageHeader
        eyebrow="Financeiro"
        title="Contas a pagar e receber"
        intro="Somente Admin. Lançamentos, pagamentos parciais, estornos e cancelamentos são auditáveis."
        actions={
          <>
            <div className="segmented" role="group" aria-label="Tipo de lançamento">
              <button
                type="button"
                className="segmented-btn"
                aria-pressed={kind === 'Receber'}
                onClick={() => setKind('Receber')}
              >
                A receber
              </button>
              <button
                type="button"
                className="segmented-btn"
                aria-pressed={kind === 'Pagar'}
                onClick={() => setKind('Pagar')}
              >
                A pagar
              </button>
            </div>
            <Button
              variant="ghost"
              size="small"
              onClick={() => setCategoriesOpen(true)}
            >
              Categorias
            </Button>
            <Button
              variant="ghost"
              iconOnly
              aria-label="Atualizar dados financeiros"
              title="Atualizar dados financeiros"
              onClick={() => void refreshAll()}
              disabled={resource.loading || dashboard.loading}
            >
              <Icon name="refresh" />
            </Button>
          </>
        }
      />

      {resource.error && <Alert kind="error">{resource.error}</Alert>}
      {notice && <Alert kind="success">{notice}</Alert>}

      <div className="page-stack">
        <section
          className="finance-section"
          aria-labelledby="finance-dashboard-title"
        >
          <div className="filter-toolbar">
            <div>
              <p className="panel-kicker">Relatório consolidado</p>
              <h2 className="panel-title" id="finance-dashboard-title">
                Dashboard financeiro
              </h2>
              {report && (
                <p className="field-hint">
                  {formatDateOnly(appliedRange.start)} a{' '}
                  {formatDateOnly(appliedRange.end)} · moeda {report.currency}
                </p>
              )}
            </div>

            <div className="filter-toolbar-fields" style={{ justifyContent: 'flex-end' }}>
              <div className="field">
                <label htmlFor="financeiro-inicio">Início</label>
                <input
                  id="financeiro-inicio"
                  className="input"
                  type="date"
                  value={rangeInput.start}
                  max={rangeInput.end}
                  onChange={(event) =>
                    setRangeInput((current) => ({
                      ...current,
                      start: event.target.value,
                    }))
                  }
                />
              </div>
              <div className="field">
                <label htmlFor="financeiro-fim">Fim</label>
                <input
                  id="financeiro-fim"
                  className="input"
                  type="date"
                  value={rangeInput.end}
                  min={rangeInput.start}
                  onChange={(event) =>
                    setRangeInput((current) => ({
                      ...current,
                      end: event.target.value,
                    }))
                  }
                />
              </div>
              <div className="filter-toolbar-actions">
                <Button
                  variant="ghost"
                  onClick={() => {
                    const currentMonth = saoPauloMonthInputRange()
                    setRangeInput(currentMonth)
                    setAppliedRange(currentMonth)
                    setRangeError('')
                  }}
                  disabled={dashboard.loading}
                >
                  Mês atual
                </Button>
                <Button
                  variant="forest"
                  onClick={applyRange}
                  disabled={dashboard.loading}
                >
                  Consultar
                </Button>
              </div>
            </div>
          </div>

          {rangeError && <Alert kind="error">{rangeError}</Alert>}

          {dashboard.loading ? (
            <LoadingState />
          ) : dashboard.error ? (
            <>
              <Alert kind="error">{dashboard.error}</Alert>
              <div className="inline-actions spaced">
                <Button
                  variant="ghost"
                  onClick={() => void dashboard.reload()}
                >
                  Tentar novamente
                </Button>
              </div>
            </>
          ) : report ? (
            <>
              <ResultSummaryBand report={report} />

              <div className="stat-grid-3">
                <StatCard
                  label="Vendas validadas (receita confirmada)"
                  value={formatBRL(report.validatedSales)}
                  tone="success"
                  meta={`Entradas em caixa: ${formatBRL(report.cashInflows)}`}
                />
                <StatCard
                  label={`Vendas pendentes (${formatInteger(report.pendingSalesCount)})`}
                  value={formatBRL(report.pendingSales)}
                  tone="amber"
                  meta="Aguardando validação do Admin"
                />
                <StatCard
                  label={`Vendas devolvidas (${formatInteger(report.returnedSalesCount)})`}
                  value={formatBRL(report.returnedSales)}
                  tone="ink"
                  meta="Excluídas da receita confirmada"
                />
                <StatCard
                  label="A receber em aberto"
                  value={formatBRL(report.receivablesOutstanding)}
                  tone={report.receivablesOutstanding > 0 ? 'amber' : 'ink'}
                  meta="Saldo pendente de recebimento"
                />
                <StatCard
                  label="A pagar em aberto"
                  value={formatBRL(report.payablesOutstanding)}
                  tone="ink"
                  meta={`Saídas em caixa: ${formatBRL(report.cashOutflows)}`}
                />
                <StatCard
                  label="Recebíveis vencidos"
                  value={formatBRL(report.overdueReceivables)}
                  tone={report.overdueReceivables > 0 ? 'danger' : 'ink'}
                  meta={
                    report.overduePayables > 0
                      ? `Pagáveis vencidos: ${formatBRL(report.overduePayables)}`
                      : 'Nenhum pagável vencido'
                  }
                />
              </div>

              <ComparisonChartCard report={report} />

              {breakdowns.length > 0 && (
                <div className="section-grid">
                  {breakdowns.map((item) => (
                    <BreakdownCard
                      key={item.title}
                      title={item.title}
                      tone={item.tone}
                      groups={item.groups}
                    />
                  ))}
                </div>
              )}
            </>
          ) : (
            <EmptyState title="Sem dados para o período selecionado." />
          )}
        </section>

        <Card>
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Lançamentos</p>
              <h2 className="panel-title">
                {kind === 'Receber' ? 'Contas a receber' : 'Contas a pagar'}
              </h2>
            </div>
            <div className="inline-actions">
              <Badge>
                {resource.loading ? '—' : formatInteger(entries.length)}
              </Badge>
              {kind === 'Pagar' && (
                <>
                  <Button
                    variant="ghost"
                    size="small"
                    onClick={() => setCategoriesOpen(true)}
                  >
                    Categorias ({formatInteger(expenseCategories.length)})
                  </Button>
                  <Button
                    variant="forest"
                    size="small"
                    onClick={() => setPayableOpen(true)}
                    disabled={expenseCategories.length === 0}
                  >
                    Nova conta a pagar
                  </Button>
                </>
              )}
            </div>
          </div>

          {resource.loading ? (
            <div className="panel-body">
              <LoadingState />
            </div>
          ) : entries.length === 0 ? (
            <EmptyState
              title={
                kind === 'Receber'
                  ? 'Nenhuma conta a receber'
                  : 'Nenhuma conta a pagar'
              }
              description={
                kind === 'Pagar' && expenseCategories.length === 0
                  ? 'Cadastre ao menos uma categoria de gasto (ex.: Bebidas, Aluguel, Gelo) para começar a lançar suas contas.'
                  : 'Os lançamentos aparecem aqui conforme forem registrados.'
              }
              action={
                kind === 'Pagar' && expenseCategories.length === 0 ? (
                  <Button
                    variant="forest"
                    onClick={() => setCategoriesOpen(true)}
                  >
                    Cadastrar categorias de gasto
                  </Button>
                ) : undefined
              }
            />
          ) : (
            <div className="finance-list">
              {entries.map((entry) => (
                <FinanceEntry
                  key={entry.id}
                  entry={entry}
                  busy={reasonBusy}
                  onPay={() => setPaymentTarget(entry)}
                  onCancel={() => openReason({ kind: 'cancel', entry })}
                  onEstornar={(paymentId) =>
                    openReason({ kind: 'estorno', entry, paymentId })
                  }
                />
              ))}
            </div>
          )}

          {kind === 'Pagar' && expenseCategories.length === 0 && (
            <div className="panel-foot">
              <span className="field-hint">
                Cadastre uma categoria de despesa ativa antes de criar contas a
                pagar.
              </span>
            </div>
          )}
        </Card>
      </div>

      {payableOpen && (
        <CreatePayableDialog
          categories={expenseCategories}
          onCreate={createPayableEntry}
          onManageCategories={() => {
            setPayableOpen(false)
            setCategoriesOpen(true)
          }}
          onClose={() => setPayableOpen(false)}
        />
      )}

      {categoriesOpen && (
        <ManageCategoriesDialog
          categories={resource.data.categories}
          onChanged={async (msg) => {
            setNotice(msg)
            await resource.reload()
          }}
          onClose={() => setCategoriesOpen(false)}
        />
      )}

      {paymentTarget && (
        <PaymentDialog
          entry={paymentTarget}
          onRegister={(amount, method, note) =>
            registerPayment(paymentTarget, amount, method, note)
          }
          onClose={() => setPaymentTarget(null)}
        />
      )}

      <ReasonDialog
        open={reasonAction !== null}
        title={
          reasonAction?.kind === 'cancel'
            ? 'Cancelar lançamento'
            : 'Estornar pagamento'
        }
        description={
          reasonAction
            ? reasonAction.kind === 'cancel'
              ? `${reasonAction.entry.description} · ${formatBRL(reasonAction.entry.remainingAmount)} em aberto. O lançamento não é apagado.`
              : `${reasonAction.entry.description} · pagamento de ${formatBRL(
                  reasonAction.entry.payments.find(
                    (payment) => payment.id === reasonAction.paymentId,
                  )?.amount ?? 0,
                )}. O estorno fica no histórico.`
            : undefined
        }
        label="Motivo"
        placeholder="Descreva o motivo para a auditoria"
        confirmLabel={
          reasonAction?.kind === 'cancel'
            ? 'Cancelar lançamento'
            : 'Estornar pagamento'
        }
        tone="danger"
        busy={reasonBusy}
        error={reasonError}
        onConfirm={(reason) => void confirmReason(reason)}
        onClose={() => setReasonAction(null)}
      />
    </div>
  )
}

function formatDateOnly(value: string): string {
  const [year, month, day] = value.split('-')
  return year && month && day ? `${day}/${month}/${year}` : value
}

function ResultSummaryBand({ report }: { report: FinanceDashboard }) {
  const netCash = report.cashInflows - report.cashOutflows
  const prevNetCash =
    report.comparison.cashInflows - report.comparison.cashOutflows
  const netCompetence = report.competenceReceipts - report.competencePayments
  const totalOverdue = report.overdueReceivables + report.overduePayables

  return (
    <section className="ops-band" aria-labelledby="resultado-periodo-title">
      <div className="ops-band-head">
        <h3 id="resultado-periodo-title" className="ops-band-title">
          Resultado operacional do período
        </h3>
        <p className="ops-band-note">Entradas − Gastos</p>
      </div>
      <div className="ops-band-grid is-three">
        <div className="ops-band-metric">
          <span
            className={[
              'ops-band-value',
              netCash > 0 ? 'is-positive' : netCash < 0 ? 'is-negative' : '',
            ]
              .filter(Boolean)
              .join(' ')}
          >
            {formatBRL(netCash)}
          </span>
          <span className="ops-band-label">Saldo líquido em caixa</span>
          <span className="ops-band-sub">
            Entradas {formatBRL(report.cashInflows)} − Saídas{' '}
            {formatBRL(report.cashOutflows)} · ant. {formatBRL(prevNetCash)}
          </span>
        </div>

        <div className="ops-band-metric">
          <span
            className={[
              'ops-band-value',
              netCompetence > 0
                ? 'is-positive'
                : netCompetence < 0
                  ? 'is-negative'
                  : '',
            ]
              .filter(Boolean)
              .join(' ')}
          >
            {formatBRL(netCompetence)}
          </span>
          <span className="ops-band-label">Saldo lançado (competência)</span>
          <span className="ops-band-sub">
            Receitas {formatBRL(report.competenceReceipts)} − Despesas{' '}
            {formatBRL(report.competencePayments)}
          </span>
        </div>

        <div className="ops-band-metric">
          <span
            className={[
              'ops-band-value',
              totalOverdue > 0 ? 'is-negative' : '',
            ]
              .filter(Boolean)
              .join(' ')}
          >
            {formatBRL(totalOverdue)}
          </span>
          <span className="ops-band-label">Total vencido em aberto</span>
          <span className="ops-band-sub">
            A receber {formatBRL(report.overdueReceivables)} · A pagar{' '}
            {formatBRL(report.overduePayables)}
          </span>
        </div>
      </div>
      <p className="ops-band-foot">
        Leitura operacional do período com base nas entradas e gastos
        registrados no sistema (não substitui apuração contábil/fiscal nem soma
        mercadoria parada em estoque).
      </p>
    </section>
  )
}

function ComparisonChartCard({ report }: { report: FinanceDashboard }) {
  const rows = [
    {
      label: 'Vendas validadas',
      current: report.validatedSales,
      previous: report.comparison.validatedSales,
      tone: 'success' as const,
    },
    {
      label: 'Receitas por competência',
      current: report.competenceReceipts,
      previous: report.comparison.competenceReceipts,
      tone: 'success' as const,
    },
    {
      label: 'Entradas realizadas (caixa)',
      current: report.cashInflows,
      previous: report.comparison.cashInflows,
      tone: 'success' as const,
    },
    {
      label: 'Despesas por competência',
      current: report.competencePayments,
      previous: report.comparison.competencePayments,
      tone: 'copper' as const,
    },
    {
      label: 'Saídas realizadas (caixa)',
      current: report.cashOutflows,
      previous: report.comparison.cashOutflows,
      tone: 'copper' as const,
    },
  ]

  const maxAmount = Math.max(
    1,
    ...rows.flatMap((row) => [row.current, row.previous]),
  )

  return (
    <Card>
      <div className="panel-head">
        <div>
          <p className="panel-kicker">Tendência do período</p>
          <h3 className="panel-title">Período atual vs. período anterior</h3>
        </div>
        <Badge>Mesma duração</Badge>
      </div>
      <div className="panel-body">
        <div className="finance-chart-legend" aria-hidden="true">
          <span className="finance-legend-item">
            <span
              className="finance-legend-swatch"
              style={{ background: 'var(--success)' }}
            />
            Receitas / entradas atuais
          </span>
          <span className="finance-legend-item">
            <span
              className="finance-legend-swatch"
              style={{ background: 'var(--copper)' }}
            />
            Despesas / saídas atuais
          </span>
          <span className="finance-legend-item">
            <span
              className="finance-legend-swatch"
              style={{ background: 'var(--line-strong)' }}
            />
            Período anterior
          </span>
        </div>

        <div className="finance-chart-list">
          {rows.map((row) => {
            const currentPct = Math.min(100, (row.current / maxAmount) * 100)
            const prevPct = Math.min(100, (row.previous / maxAmount) * 100)
            const delta = formatDeltaPercent(row.current, row.previous)
            const isExpense = row.tone === 'copper'
            const deltaClass =
              delta.direction === 'flat'
                ? 'delta-badge'
                : (delta.direction === 'up' && !isExpense) ||
                    (delta.direction === 'down' && isExpense)
                  ? 'delta-badge is-up'
                  : 'delta-badge is-down'

            return (
              <div
                className="finance-chart-row"
                key={row.label}
                role="group"
                aria-label={`${row.label}: atual ${formatBRL(row.current)}, anterior ${formatBRL(row.previous)}, variação ${delta.label}`}
              >
                <div className="finance-chart-head">
                  <span className="finance-chart-label">{row.label}</span>
                  <span className="finance-chart-values">
                    <strong>{formatBRL(row.current)}</strong>
                    <span className="text-muted">
                      ant. {formatBRL(row.previous)}
                    </span>
                    <span className={deltaClass}>{delta.label}</span>
                  </span>
                </div>
                <div className="finance-bar-track" aria-hidden="true">
                  <div
                    className={`finance-bar-fill tone-${row.tone}`}
                    style={{ width: `${currentPct}%` }}
                  />
                </div>
                <div
                  className="finance-bar-track is-secondary"
                  aria-hidden="true"
                >
                  <div
                    className="finance-bar-fill tone-muted"
                    style={{ width: `${prevPct}%` }}
                  />
                </div>
              </div>
            )
          })}
        </div>
      </div>
    </Card>
  )
}

function BreakdownCard({
  title,
  tone,
  groups,
}: {
  title: string
  tone: 'success' | 'copper'
  groups: Array<{ label: string; amount: number }>
}) {
  const total = groups.reduce((sum, group) => sum + group.amount, 0)

  return (
    <Card>
      <div className="panel-head">
        <div>
          <p className="panel-kicker">Composição</p>
          <h3 className="panel-title">{title}</h3>
        </div>
        <Badge>{formatBRL(total)}</Badge>
      </div>
      <div className="panel-body">
        <div className="finance-chart-list">
          {groups.map((group) => {
            const share = total > 0 ? (group.amount / total) * 100 : 0
            const shareText = new Intl.NumberFormat('pt-BR', {
              maximumFractionDigits: 1,
            }).format(share)
            return (
              <div
                className="finance-chart-row"
                key={group.label}
                role="group"
                aria-label={`${group.label}: ${formatBRL(group.amount)} (${shareText}%)`}
              >
                <div className="finance-chart-head">
                  <span className="finance-chart-label">{group.label}</span>
                  <span className="finance-chart-values">
                    <span className="text-muted">{shareText}%</span>
                    <strong>{formatBRL(group.amount)}</strong>
                  </span>
                </div>
                <div className="finance-bar-track" aria-hidden="true">
                  <div
                    className={`finance-bar-fill tone-${tone}`}
                    style={{ width: `${Math.min(100, share)}%` }}
                  />
                </div>
              </div>
            )
          })}
        </div>
      </div>
    </Card>
  )
}

function FinanceEntry({
  entry,
  busy,
  onPay,
  onCancel,
  onEstornar,
}: {
  entry: FinancialEntry
  busy: boolean
  onPay: () => void
  onCancel: () => void
  onEstornar: (paymentId: string) => void
}) {
  const active = entry.status !== 'Pago' && entry.status !== 'Cancelado'

  return (
    <article className="finance-entry">
      <div className="finance-entry-head">
        <div>
          <h3 className="finance-entry-title">{entry.description}</h3>
          <p className="finance-entry-meta">
            <span>{entry.categoryName}</span>
            <span>Vence {formatDateSaoPaulo(entry.dueDateUtc)}</span>
            <span>Competência {formatDateSaoPaulo(entry.competenceDateUtc)}</span>
            {entry.supplier && <span>Fornecedor {entry.supplier}</span>}
            {entry.saleId && <span>Origem: venda validada</span>}
          </p>
        </div>
        <Badge kind={entryStatusKind(entry.status)}>{entry.status}</Badge>
      </div>

      <div className="entry-figures">
        <div className="entry-figure">
          <span className="label">Ajustado</span>
          <span className="value">{formatBRL(entry.adjustedAmount)}</span>
        </div>
        <div className="entry-figure">
          <span className="label">Pago</span>
          <span className="value">{formatBRL(entry.paidAmount)}</span>
        </div>
        <div className="entry-figure">
          <span className="label">Restante</span>
          <span className="value">{formatBRL(entry.remainingAmount)}</span>
        </div>
      </div>

      {entry.cancellationReason && (
        <p className="entry-note">
          Cancelamento: {entry.cancellationReason}
        </p>
      )}

      {entry.payments.length > 0 && (
        <div className="finance-payments">
          <p className="panel-kicker">Pagamentos</p>
          {entry.payments.map((payment) => (
            <div className="payment-line" key={payment.id}>
              <div className="payment-info">
                <span className="cell-title">
                  {formatBRL(payment.amount)} · {methodLabel(payment.method)}
                </span>
                <span className="cell-meta">
                  {formatDateTimeSaoPaulo(payment.paidAtUtc)} · {payment.status}
                  {payment.estornoReason
                    ? ` · ${payment.estornoReason}`
                    : ''}
                </span>
              </div>
              {payment.status === 'Confirmado' && entry.status !== 'Cancelado' && (
                <Button
                  variant="ghost"
                  size="small"
                  onClick={() => onEstornar(payment.id)}
                  disabled={busy}
                >
                  Estornar
                </Button>
              )}
            </div>
          ))}
        </div>
      )}

      {active && (
        <div className="finance-entry-actions">
          <Button variant="forest" size="small" onClick={onPay} disabled={busy}>
            Registrar pagamento
          </Button>
          {entry.paidAmount === 0 && (
            <Button
              variant="ghost"
              size="small"
              onClick={onCancel}
              disabled={busy}
            >
              Cancelar conta
            </Button>
          )}
        </div>
      )}
    </article>
  )
}

function CreatePayableDialog({
  categories,
  onCreate,
  onManageCategories,
  onClose,
}: {
  categories: FinancialCategory[]
  onCreate: (payload: {
    categoryId: string
    description: string
    amount: number
    dueDateUtc: string
    supplier?: string
  }) => Promise<void>
  onManageCategories: () => void
  onClose: () => void
}) {
  const [categoryId, setCategoryId] = useState(categories[0]?.id ?? '')
  const activeCategoryId = categories.some((cat) => cat.id === categoryId)
    ? categoryId
    : (categories[0]?.id ?? '')
  const [description, setDescription] = useState('')
  const [amount, setAmount] = useState('')
  const [dueDate, setDueDate] = useState(saoPauloDateInput())
  const [supplier, setSupplier] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = Number(amount)
    if (!activeCategoryId) {
      setError('Selecione uma categoria de despesa.')
      return
    }
    if (!description.trim() || !dueDate) {
      setError('Informe descrição e vencimento.')
      return
    }
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Informe um valor maior que zero.')
      return
    }

    setBusy(true)
    setError('')
    try {
      await onCreate({
        categoryId: activeCategoryId,
        description: description.trim(),
        amount: parsedAmount,
        dueDateUtc: saoPauloDateStartUtc(dueDate),
        supplier: supplier.trim() || undefined,
      })
      onClose()
    } catch (cause) {
      setError(
        errorMessage(cause, 'Não foi possível criar a conta a pagar.'),
      )
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog
      open
      title="Nova conta a pagar"
      onClose={busy ? () => undefined : onClose}
    >
      <p className="dialog-text">
        A competência é registrada na data de hoje. O vencimento é o prazo
        informado para pagamento.
      </p>
      <form onSubmit={submit}>
        <FormField id="despesa-categoria" label="Categoria">
          <select
            value={activeCategoryId}
            onChange={(event) => setCategoryId(event.target.value)}
            disabled={busy || categories.length === 0}
            required
          >
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </select>
        </FormField>
        <div style={{ marginTop: -8, marginBottom: 14 }}>
          <button
            type="button"
            className="uploader-url-toggle"
            onClick={onManageCategories}
            disabled={busy}
          >
            Gerenciar ou criar nova categoria de gasto
          </button>
        </div>
        <FormField id="despesa-descricao" label="Descrição">
          <input
            type="text"
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            placeholder="Ex.: fornecedor de bebidas"
            maxLength={200}
            disabled={busy}
            required
          />
        </FormField>
        <div className="dialog-grid">
          <FormField id="despesa-valor" label="Valor">
            <input
              type="number"
              min="0.01"
              step="0.01"
              inputMode="decimal"
              value={amount}
              onChange={(event) => setAmount(event.target.value)}
              placeholder="0,00"
              disabled={busy}
              required
            />
          </FormField>
          <FormField id="despesa-vencimento" label="Vencimento">
            <input
              type="date"
              value={dueDate}
              onChange={(event) => setDueDate(event.target.value)}
              disabled={busy}
              required
            />
          </FormField>
        </div>
        <FormField id="despesa-fornecedor" label="Fornecedor (opcional)">
          <input
            type="text"
            value={supplier}
            onChange={(event) => setSupplier(event.target.value)}
            maxLength={160}
            disabled={busy}
          />
        </FormField>
        {error && (
          <p className="field-error" role="alert">
            {error}
          </p>
        )}
        <div className="dialog-actions">
          <Button variant="ghost" onClick={onClose} disabled={busy}>
            Cancelar
          </Button>
          <Button
            variant="forest"
            type="submit"
            disabled={busy || categories.length === 0}
          >
            {busy ? 'Criando…' : 'Criar conta a pagar'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

function PaymentDialog({
  entry,
  onRegister,
  onClose,
}: {
  entry: FinancialEntry
  onRegister: (
    amount: number,
    method: PaymentMethod,
    note?: string,
  ) => Promise<void>
  onClose: () => void
}) {
  const [amount, setAmount] = useState(
    entry.remainingAmount > 0 ? entry.remainingAmount.toFixed(2) : '',
  )
  const [method, setMethod] = useState<PaymentMethod>('PIX')
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsed = Number(amount)
    if (!Number.isFinite(parsed) || parsed <= 0) {
      setError('Informe um valor maior que zero.')
      return
    }
    if (parsed > entry.remainingAmount + 0.001) {
      setError('O pagamento não pode exceder o valor restante.')
      return
    }

    setBusy(true)
    setError('')
    try {
      await onRegister(parsed, method, note.trim() || undefined)
      onClose()
    } catch (cause) {
      setError(errorMessage(cause, 'Não foi possível registrar o pagamento.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog
      open
      title="Registrar pagamento"
      onClose={busy ? () => undefined : onClose}
    >
      <p className="dialog-context">
        {entry.description}
        <span>
          Restante {formatBRL(entry.remainingAmount)} · vence{' '}
          {formatDateSaoPaulo(entry.dueDateUtc)}
        </span>
      </p>
      <form onSubmit={submit}>
        <div className="dialog-grid">
          <FormField id="pagamento-valor" label="Valor">
            <input
              type="number"
              min="0.01"
              step="0.01"
              inputMode="decimal"
              value={amount}
              onChange={(event) => setAmount(event.target.value)}
              disabled={busy}
              required
            />
          </FormField>
          <FormField id="pagamento-forma" label="Forma">
            <select
              value={method}
              onChange={(event) =>
                setMethod(event.target.value as PaymentMethod)
              }
              disabled={busy}
            >
              {PAYMENT_METHODS.map((item) => (
                <option key={item.value} value={item.value}>
                  {item.label}
                </option>
              ))}
            </select>
          </FormField>
        </div>
        <FormField id="pagamento-observacao" label="Observação (opcional)">
          <input
            type="text"
            value={note}
            onChange={(event) => setNote(event.target.value)}
            maxLength={200}
            disabled={busy}
          />
        </FormField>
        {error && (
          <p className="field-error" role="alert">
            {error}
          </p>
        )}
        <div className="dialog-actions">
          <Button variant="ghost" onClick={onClose} disabled={busy}>
            Cancelar
          </Button>
          <Button variant="forest" type="submit" disabled={busy}>
            {busy ? 'Registrando…' : 'Registrar pagamento'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

function ManageCategoriesDialog({
  categories,
  onChanged,
  onClose,
}: {
  categories: FinancialCategory[]
  onChanged: (noticeMessage: string) => Promise<void>
  onClose: () => void
}) {
  const [tabKind, setTabKind] = useState<FinancialCategoryKind>('Despesa')
  const [newName, setNewName] = useState('')
  const [editingId, setEditingId] = useState<string | null>(null)
  const [editingName, setEditingName] = useState('')
  const [deactivateTarget, setDeactivateTarget] =
    useState<FinancialCategory | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const visibleCategories = categories.filter(
    (category) => category.kind === tabKind && category.isActive,
  )

  const availablePresets =
    tabKind === 'Despesa'
      ? EXPENSE_CATEGORY_PRESETS.filter(
          (preset) =>
            !visibleCategories.some(
              (cat) => cat.name.trim().toLowerCase() === preset.toLowerCase(),
            ),
        )
      : []

  async function handleCreate(nameToCreate: string) {
    const trimmed = nameToCreate.trim()
    if (!trimmed) {
      setError('Informe o nome da categoria.')
      return
    }
    setBusy(true)
    setError('')
    try {
      await createFinanceCategory(trimmed, tabKind)
      setNewName('')
      await onChanged(`Categoria "${trimmed}" criada.`)
    } catch (cause) {
      setError(errorMessage(cause, 'Não foi possível criar a categoria.'))
    } finally {
      setBusy(false)
    }
  }

  async function handleFormSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await handleCreate(newName)
  }

  async function handleRename(categoryId: string) {
    const trimmed = editingName.trim()
    if (!trimmed) {
      setError('Informe o novo nome da categoria.')
      return
    }
    setBusy(true)
    setError('')
    try {
      await updateFinanceCategory(categoryId, trimmed)
      setEditingId(null)
      setEditingName('')
      await onChanged(`Categoria renomeada para "${trimmed}".`)
    } catch (cause) {
      setError(errorMessage(cause, 'Não foi possível renomear a categoria.'))
    } finally {
      setBusy(false)
    }
  }

  async function confirmDeactivate() {
    if (!deactivateTarget) return
    const target = deactivateTarget
    setBusy(true)
    setError('')
    try {
      await deactivateFinanceCategory(target.id)
      setDeactivateTarget(null)
      await onChanged(`Categoria "${target.name}" inativada.`)
    } catch (cause) {
      setDeactivateTarget(null)
      setError(errorMessage(cause, 'Não foi possível inativar a categoria.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Dialog
        open
        title="Categorias financeiras"
        onClose={busy ? () => undefined : onClose}
      >
        <p className="dialog-text">
          Organize seus gastos (fornecedores, contas fixas, equipe) e receitas
          para acompanhar para onde vai o dinheiro do bar no gráfico de
          composição.
        </p>

        <div
          className="segmented"
          role="group"
          aria-label="Tipo de categoria"
          style={{ marginBottom: 16 }}
        >
          <button
            type="button"
            className="segmented-btn"
            aria-pressed={tabKind === 'Despesa'}
            onClick={() => {
              setTabKind('Despesa')
              setEditingId(null)
              setError('')
            }}
            disabled={busy}
          >
            Despesas (gastos)
          </button>
          <button
            type="button"
            className="segmented-btn"
            aria-pressed={tabKind === 'Receita'}
            onClick={() => {
              setTabKind('Receita')
              setEditingId(null)
              setError('')
            }}
            disabled={busy}
          >
            Receitas
          </button>
        </div>

        {availablePresets.length > 0 && (
          <div className="category-preset-box">
            <span className="panel-kicker">Sugestões rápidas para bar</span>
            <div className="category-preset-list">
              {availablePresets.map((preset) => (
                <Button
                  key={preset}
                  variant="ghost"
                  size="small"
                  onClick={() => void handleCreate(preset)}
                  disabled={busy}
                >
                  + {preset}
                </Button>
              ))}
            </div>
          </div>
        )}

        <form className="category-add-form" onSubmit={handleFormSubmit}>
          <FormField
            id="nova-categoria-nome"
            label={
              tabKind === 'Despesa'
                ? 'Nova categoria de gasto'
                : 'Nova categoria de receita'
            }
          >
            <input
              type="text"
              value={newName}
              onChange={(event) => setNewName(event.target.value)}
              placeholder={
                tabKind === 'Despesa'
                  ? 'Ex.: Gelo e Carvão'
                  : 'Ex.: Eventos / Couvert'
              }
              maxLength={80}
              disabled={busy}
            />
          </FormField>
          <Button
            variant="forest"
            type="submit"
            disabled={busy || !newName.trim()}
          >
            Adicionar
          </Button>
        </form>

        {error && (
          <p className="field-error" role="alert">
            {error}
          </p>
        )}

        {visibleCategories.length === 0 ? (
          <EmptyState
            title={
              tabKind === 'Despesa'
                ? 'Nenhuma categoria de gasto ativa'
                : 'Nenhuma categoria de receita ativa'
            }
            description="Clique em uma sugestão acima ou digite o nome para criar."
          />
        ) : (
          <div className="category-manager-list">
            {visibleCategories.map((category) => {
              const isSystemDefault =
                category.kind === 'Receita' &&
                category.name.trim().toLowerCase() === 'vendas'
              const isEditing = editingId === category.id

              return (
                <div className="category-manager-row" key={category.id}>
                  {isEditing ? (
                    <div className="category-edit-inline">
                      <input
                        className="input"
                        type="text"
                        aria-label={`Novo nome para ${category.name}`}
                        value={editingName}
                        onChange={(event) => setEditingName(event.target.value)}
                        maxLength={80}
                        disabled={busy}
                      />
                      <Button
                        variant="forest"
                        size="small"
                        onClick={() => void handleRename(category.id)}
                        disabled={busy || !editingName.trim()}
                      >
                        Salvar
                      </Button>
                      <Button
                        variant="ghost"
                        size="small"
                        onClick={() => {
                          setEditingId(null)
                          setEditingName('')
                        }}
                        disabled={busy}
                      >
                        Cancelar
                      </Button>
                    </div>
                  ) : (
                    <>
                      <div className="inline-actions">
                        <span className="cell-title">{category.name}</span>
                        {isSystemDefault && <Badge>Padrão do sistema</Badge>}
                      </div>
                      <div className="row-actions">
                        {!isSystemDefault && (
                          <>
                            <Button
                              variant="ghost"
                              size="small"
                              onClick={() => {
                                setEditingId(category.id)
                                setEditingName(category.name)
                                setError('')
                              }}
                              disabled={busy}
                            >
                              Renomear
                            </Button>
                            <Button
                              variant="ghost"
                              size="small"
                              onClick={() => setDeactivateTarget(category)}
                              disabled={busy}
                            >
                              Inativar
                            </Button>
                          </>
                        )}
                      </div>
                    </>
                  )}
                </div>
              )
            })}
          </div>
        )}

        <div className="dialog-actions">
          <Button variant="ghost" onClick={onClose} disabled={busy}>
            Concluir
          </Button>
        </div>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deactivateTarget)}
        title="Inativar categoria"
        description={`Inativar a categoria "${deactivateTarget?.name ?? ''}"? Lançamentos anteriores continuam preservados no histórico.`}
        confirmLabel="Inativar categoria"
        tone="danger"
        busy={busy}
        onConfirm={() => void confirmDeactivate()}
        onClose={() => setDeactivateTarget(null)}
      />
    </>
  )
}
