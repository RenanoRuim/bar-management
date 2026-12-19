import { useCallback, useState, type FormEvent } from 'react'
import {
  compensateStock,
  getPendingReviews,
  getPendingSales,
  getRejectedReviews,
  getSectorProducts,
  reviewInternalConsumption,
  reviewSale,
  type InternalConsumptionReview,
  type Product,
  type Sale,
  type StockSector,
} from '../api/products'
import {
  Alert,
  Badge,
  Button,
  Card,
  DataTable,
  Dialog,
  EmptyState,
  FormField,
  Icon,
  LoadingState,
  ReasonDialog,
  type DataTableColumn,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import {
  formatBRL,
  formatDateTimeSaoPaulo,
  formatInteger,
  formatTableLabel,
} from '../lib/format'

interface ApprovalsData {
  pending: InternalConsumptionReview[]
  rejected: InternalConsumptionReview[]
  sales: Sale[]
  products: Product[]
}

const EMPTY_APPROVALS: ApprovalsData = {
  pending: [],
  rejected: [],
  sales: [],
  products: [],
}

interface ReviewAction {
  review: InternalConsumptionReview
  approved: boolean
}

interface SaleAction {
  sale: Sale
  validated: boolean
}

export default function ApprovalsPage() {
  const [sector, setSector] = useState<StockSector>('Bar')
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const [reviewAction, setReviewAction] = useState<ReviewAction | null>(null)
  const [saleAction, setSaleAction] = useState<SaleAction | null>(null)
  const [compensation, setCompensation] =
    useState<InternalConsumptionReview | null>(null)
  const [compensationError, setCompensationError] = useState('')

  const load = useCallback(async (): Promise<ApprovalsData> => {
    const [pending, rejected, sales, products] = await Promise.all([
      getPendingReviews(sector),
      getRejectedReviews(sector),
      getPendingSales(),
      getSectorProducts(sector),
    ])
    return { pending, rejected, sales, products }
  }, [sector])

  const resource = useApiResource(load, EMPTY_APPROVALS)

  function productName(productId: string): string {
    return (
      resource.data.products.find((product) => product.id === productId)?.name ??
      'Produto fora do catálogo ativo'
    )
  }

  function switchSector(next: StockSector) {
    if (next === sector) return
    setActionError('')
    setNotice('')
    setSector(next)
  }

  function openReview(review: InternalConsumptionReview, approved: boolean) {
    setActionError('')
    setNotice('')
    setReviewAction({ review, approved })
  }

  function openSale(sale: Sale, validated: boolean) {
    setActionError('')
    setNotice('')
    setSaleAction({ sale, validated })
  }

  function openCompensation(review: InternalConsumptionReview) {
    setActionError('')
    setNotice('')
    setCompensationError('')
    setCompensation(review)
  }

  async function confirmReview(reason: string) {
    if (!reviewAction) return
    const { review, approved } = reviewAction
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      await reviewInternalConsumption(sector, review.id, approved, reason)
      setReviewAction(null)
      setNotice(
        approved
          ? 'Consumo interno aprovado.'
          : 'Consumo interno rejeitado; o saldo não foi alterado.',
      )
      await resource.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível revisar o consumo interno.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function confirmCompensation(delta: number, justification: string) {
    if (!compensation) return
    setBusy(true)
    setCompensationError('')
    setActionError('')
    setNotice('')
    try {
      await compensateStock(
        sector,
        compensation.productId,
        compensation.movementId,
        delta,
        justification,
      )
      setCompensation(null)
      setNotice('Ajuste compensatório registrado no histórico.')
      await resource.reload()
    } catch (cause) {
      setCompensationError(
        errorMessage(cause, 'Não foi possível registrar o ajuste.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function confirmSaleReview(reason: string) {
    if (!saleAction) return
    const { sale, validated } = saleAction
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      await reviewSale(sale.id, validated, reason)
      setSaleAction(null)
      setNotice(
        validated
          ? `Fechamento da mesa ${sale.tableName} validado.`
          : `Fechamento devolvido; o pedido da mesa ${sale.tableName} foi reaberto.`,
      )
      await resource.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível revisar o fechamento.'),
      )
    } finally {
      setBusy(false)
    }
  }

  const pendingColumns: DataTableColumn<InternalConsumptionReview>[] = [
    {
      key: 'product',
      header: 'Produto',
      cell: (review) => (
        <>
          <span className="cell-title">{productName(review.productId)}</span>
          <span className="cell-meta">{sector}</span>
        </>
      ),
    },
    {
      key: 'quantity',
      header: 'Saída',
      align: 'right',
      cell: (review) => formatInteger(review.quantity),
    },
    {
      key: 'quantityAfter',
      header: 'Saldo após',
      align: 'right',
      cell: (review) => formatInteger(review.quantityAfter),
    },
    {
      key: 'createdAt',
      header: 'Registrado em',
      cell: (review) => formatDateTimeSaoPaulo(review.createdAtUtc),
    },
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (review) => (
        <div className="row-actions">
          <Button
            variant="forest"
            size="small"
            onClick={() => openReview(review, true)}
            disabled={busy}
          >
            Aprovar
          </Button>
          <Button
            variant="ghost"
            size="small"
            onClick={() => openReview(review, false)}
            disabled={busy}
          >
            Rejeitar
          </Button>
        </div>
      ),
    },
  ]

  const rejectedColumns: DataTableColumn<InternalConsumptionReview>[] = [
    {
      key: 'product',
      header: 'Produto',
      cell: (review) => (
        <span className="cell-title">{productName(review.productId)}</span>
      ),
    },
    {
      key: 'quantity',
      header: 'Saída',
      align: 'right',
      cell: (review) => formatInteger(review.quantity),
    },
    {
      key: 'reason',
      header: 'Motivo da rejeição',
      cell: (review) => review.reviewReason ?? '—',
    },
    {
      key: 'createdAt',
      header: 'Registrado em',
      cell: (review) => formatDateTimeSaoPaulo(review.createdAtUtc),
    },
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (review) => (
        <Button
          variant="ghost"
          size="small"
          onClick={() => openCompensation(review)}
          disabled={busy}
        >
          Ajuste compensatório
        </Button>
      ),
    },
  ]

  const reviewDescription = reviewAction
    ? `${productName(reviewAction.review.productId)} · saída de ${formatInteger(
        reviewAction.review.quantity,
      )} un. · saldo após a saída: ${formatInteger(
        reviewAction.review.quantityAfter,
      )}`
    : undefined

  return (
    <div>
      <PageHeader
        eyebrow="Aprovações"
        title="Pendências"
        intro="Consumo interno, fechamentos e ajustes compensatórios exigem revisão do Admin."
        actions={
          <>
            <div className="segmented" role="group" aria-label="Setor">
              {(['Bar', 'Cozinha'] as const).map((option) => (
                <button
                  key={option}
                  type="button"
                  className="segmented-btn"
                  aria-pressed={sector === option}
                  onClick={() => switchSector(option)}
                  disabled={busy}
                >
                  {option}
                </button>
              ))}
            </div>
            <Button
              variant="ghost"
              iconOnly
              aria-label="Atualizar pendências"
              title="Atualizar pendências"
              onClick={() => void resource.reload()}
              disabled={resource.loading || busy}
            >
              <Icon name="refresh" />
            </Button>
          </>
        }
      />

      {actionError && !reviewAction && !saleAction && (
        <Alert kind="error">{actionError}</Alert>
      )}
      {notice && <Alert kind="success">{notice}</Alert>}
      {resource.error && (
        <>
          <Alert kind="error">{resource.error}</Alert>
          <div className="inline-actions spaced">
            <Button variant="ghost" onClick={() => void resource.reload()}>
              Tentar novamente
            </Button>
          </div>
        </>
      )}

      <div className="page-stack">
        <Card>
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Consumo interno</p>
              <h2 className="panel-title">Pendente · {sector}</h2>
            </div>
            <Badge kind="pending">
              {resource.loading
                ? '—'
                : formatInteger(resource.data.pending.length)}
            </Badge>
          </div>
          <div className="panel-body tight">
            {resource.loading ? (
              <LoadingState />
            ) : (
              <DataTable
                columns={pendingColumns}
                rows={resource.data.pending}
                rowKey={(review) => review.id}
                caption={`Revisões de consumo interno pendentes do setor ${sector}`}
                empty={
                  <EmptyState
                    title="Nenhuma revisão pendente"
                    description="Consumos internos registrados por Funcionários aparecem aqui."
                  />
                }
              />
            )}
          </div>
        </Card>

        {resource.data.rejected.length > 0 && (
          <Card>
            <div className="panel-head">
              <div>
                <p className="panel-kicker">Rejeitados</p>
                <h2 className="panel-title">Consumos rejeitados · {sector}</h2>
              </div>
              <Badge kind="devolvida">
                {resource.loading
                  ? '—'
                  : formatInteger(resource.data.rejected.length)}
              </Badge>
            </div>
            <div className="panel-body tight">
              <DataTable
                columns={rejectedColumns}
                rows={resource.data.rejected}
                rowKey={(review) => review.id}
                caption={`Consumos internos rejeitados do setor ${sector}`}
              />
            </div>
          </Card>
        )}

        <section
          className="stack-section"
          aria-labelledby="fechamentos-pendentes"
        >
          <div className="section-head">
            <div>
              <p className="panel-kicker">Fechamentos</p>
              <h2 id="fechamentos-pendentes" className="panel-title">
                Pendentes de validação
              </h2>
            </div>
            <Badge kind="pending">
              {resource.loading
                ? '—'
                : formatInteger(resource.data.sales.length)}
            </Badge>
          </div>

          {resource.loading ? (
            <Card>
              <LoadingState />
            </Card>
          ) : resource.data.sales.length === 0 ? (
            <Card>
              <EmptyState
                title="Nenhum fechamento pendente"
                description="Contas fechadas pelas mesas aparecem aqui para validação."
              />
            </Card>
          ) : (
            resource.data.sales.map((sale) => (
              <article className="review-card" key={sale.id}>
                <div className="review-card-head">
                  <div>
                    <p className="panel-kicker">Fechamento</p>
                    <h3 className="review-card-title">
                      {formatTableLabel(sale.tableName)}
                    </h3>
                    <p className="field-hint">
                      Fechado em {formatDateTimeSaoPaulo(sale.createdAtUtc)}
                    </p>
                  </div>
                  <div className="review-card-total">
                    <span className="panel-kicker">Total</span>
                    <div className="order-total">
                      {formatBRL(sale.total)}
                    </div>
                  </div>
                </div>

                {sale.items.length === 0 ? (
                  <p className="field-hint review-card-note">
                    Itens não detalhados nesta listagem.
                  </p>
                ) : (
                  <ul className="sale-items">
                    {sale.items.map((item) => (
                      <li className="sale-item" key={item.id}>
                        <span className="sale-item-name">{item.name}</span>
                        <span className="sale-item-meta">
                          {formatInteger(item.quantityRemaining)} ×{' '}
                          {formatBRL(item.unitPrice)}
                        </span>
                        <span className="sale-item-value">
                          {formatBRL(item.subtotal)}
                        </span>
                      </li>
                    ))}
                  </ul>
                )}

                <div className="review-card-actions">
                  <Button
                    variant="forest"
                    onClick={() => openSale(sale, true)}
                    disabled={busy}
                  >
                    Validar
                  </Button>
                  <Button
                    variant="ghost"
                    onClick={() => openSale(sale, false)}
                    disabled={busy}
                  >
                    Devolver para correção
                  </Button>
                </div>
              </article>
            ))
          )}
        </section>
      </div>

      <ReasonDialog
        open={reviewAction !== null}
        title={
          reviewAction?.approved
            ? 'Aprovar consumo interno'
            : 'Rejeitar consumo interno'
        }
        description={reviewDescription}
        label="Motivo"
        confirmLabel={reviewAction?.approved ? 'Aprovar' : 'Rejeitar'}
        tone={reviewAction?.approved ? 'primary' : 'danger'}
        busy={busy}
        error={actionError}
        onConfirm={(reason) => void confirmReview(reason)}
        onClose={() => setReviewAction(null)}
      />

      <ReasonDialog
        open={saleAction !== null}
        title={
          saleAction?.validated
            ? 'Validar fechamento'
            : 'Devolver para correção'
        }
        description={
          saleAction
            ? `Mesa ${saleAction.sale.tableName} · ${formatBRL(
                saleAction.sale.total,
              )}. ${
                saleAction.validated
                  ? 'Os valores serão confirmados no relatório financeiro.'
                  : 'O pedido será reaberto para correção.'
              }`
            : undefined
        }
        label={
          saleAction?.validated
            ? 'Motivo da validação'
            : 'Motivo da devolução'
        }
        confirmLabel={
          saleAction?.validated ? 'Validar' : 'Devolver para correção'
        }
        tone={saleAction?.validated ? 'primary' : 'danger'}
        busy={busy}
        error={actionError}
        onConfirm={(reason) => void confirmSaleReview(reason)}
        onClose={() => setSaleAction(null)}
      />

      {compensation && (
        <CompensationDialog
          review={compensation}
          productLabel={productName(compensation.productId)}
          busy={busy}
          error={compensationError}
          onConfirm={(delta, justification) =>
            void confirmCompensation(delta, justification)
          }
          onClose={() => setCompensation(null)}
        />
      )}
    </div>
  )
}

function CompensationDialog({
  review,
  productLabel,
  busy,
  error,
  onConfirm,
  onClose,
}: {
  review: InternalConsumptionReview
  productLabel: string
  busy: boolean
  error: string
  onConfirm: (delta: number, justification: string) => void
  onClose: () => void
}) {
  const [delta, setDelta] = useState('')
  const [justification, setJustification] = useState('')
  const [invalid, setInvalid] = useState('')

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const value = Number(delta)
    if (!Number.isInteger(value) || value === 0 || value === -2147483648) {
      setInvalid('Informe um ajuste inteiro diferente de zero dentro do limite suportado.')
      return
    }
    if (justification.trim().length < 3) {
      setInvalid('Informe uma justificativa com ao menos 3 caracteres.')
      return
    }
    setInvalid('')
    onConfirm(value, justification.trim())
  }

  return (
    <Dialog
      open
      title="Ajuste compensatório"
      onClose={busy ? () => undefined : onClose}
    >
      <p className="dialog-text">
        {productLabel} · saída de {formatInteger(review.quantity)} un. · saldo
        após a saída: {formatInteger(review.quantityAfter)}
      </p>
      <form onSubmit={handleSubmit}>
        <FormField
          id="ajuste-delta"
          label="Ajuste de quantidade"
          hint="Positivo para entrada, negativo para retirada."
        >
          <input
            type="number"
            step="1"
            inputMode="numeric"
            value={delta}
            onChange={(event) => {
              setDelta(event.target.value)
              if (invalid) setInvalid('')
            }}
            placeholder="Ex.: -1"
            required
          />
        </FormField>
        <FormField
          id="ajuste-justificativa"
          label="Justificativa"
          hint="O ajuste fica registrado no histórico do produto."
        >
          <textarea
            rows={3}
            value={justification}
            onChange={(event) => {
              setJustification(event.target.value)
              if (invalid) setInvalid('')
            }}
            maxLength={500}
            required
          />
        </FormField>
        {(invalid || error) && (
          <p className="field-error" role="alert">
            {invalid || error}
          </p>
        )}
        <div className="dialog-actions">
          <Button variant="ghost" onClick={onClose} disabled={busy}>
            Cancelar
          </Button>
          <Button variant="forest" type="submit" disabled={busy}>
            {busy ? 'Registrando…' : 'Registrar ajuste'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
