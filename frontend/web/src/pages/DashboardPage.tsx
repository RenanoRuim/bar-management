import { useCallback } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  getFinanceDashboard,
  getPendingReviews,
  getPendingSales,
  getSectorProducts,
  type FinanceDashboard,
  type InternalConsumptionReview,
  type Product,
  type Sale,
} from '../api/products'
import {
  Alert,
  Badge,
  Button,
  Card,
  EmptyState,
  Icon,
  LoadingState,
  StatCard,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { useAuth } from '../context/AuthContext'
import { useApiResource } from '../hooks/useApiResource'
import {
  formatBRL,
  formatInteger,
  formatTableLabel,
  monthRangeUtc,
} from '../lib/format'

interface DashboardData {
  productsBar: Product[]
  productsCozinha: Product[]
  reviewsBar: InternalConsumptionReview[]
  reviewsCozinha: InternalConsumptionReview[]
  pendingSales: Sale[]
  dashboard: FinanceDashboard | null
}

const EMPTY_DASHBOARD: DashboardData = {
  productsBar: [],
  productsCozinha: [],
  reviewsBar: [],
  reviewsCozinha: [],
  pendingSales: [],
  dashboard: null,
}

export default function DashboardPage() {
  const { isAdmin } = useAuth()
  const navigate = useNavigate()

  const load = useCallback(async (): Promise<DashboardData> => {
    const [bar, cozinha] = await Promise.all([
      getSectorProducts('Bar'),
      getSectorProducts('Cozinha'),
    ])

    if (!isAdmin) {
      return { ...EMPTY_DASHBOARD, productsBar: bar, productsCozinha: cozinha }
    }

    const range = monthRangeUtc()
    const [reviewsBar, reviewsCozinha, sales, report] = await Promise.all([
      getPendingReviews('Bar'),
      getPendingReviews('Cozinha'),
      getPendingSales(),
      getFinanceDashboard(range.start, range.end),
    ])

    return {
      productsBar: bar,
      productsCozinha: cozinha,
      reviewsBar,
      reviewsCozinha,
      pendingSales: sales,
      dashboard: report,
    }
  }, [isAdmin])

  const { data, loading, error, reload } = useApiResource(
    load,
    EMPTY_DASHBOARD,
  )

  const totalProducts = data.productsBar.length + data.productsCozinha.length
  const totalUnits =
    data.productsBar.reduce((sum, product) => sum + product.quantity, 0) +
    data.productsCozinha.reduce((sum, product) => sum + product.quantity, 0)
  const pendingReviewsTotal =
    data.reviewsBar.length + data.reviewsCozinha.length
  const dashboard = data.dashboard

  return (
    <div>
      <PageHeader
        eyebrow="Visão geral"
        title="Painel administrativo"
        intro="Resumo da operação com os dados atuais do sistema."
        actions={
          <Button
            variant="ghost"
            iconOnly
            aria-label="Atualizar painel"
            title="Atualizar painel"
            onClick={() => void reload()}
            disabled={loading}
          >
            <Icon name="refresh" />
          </Button>
        }
      />

      {loading ? (
        <LoadingState />
      ) : error ? (
        <>
          <Alert kind="error">{error}</Alert>
          <div className="inline-actions">
            <Button variant="ghost" onClick={() => void reload()}>
              Tentar novamente
            </Button>
          </div>
        </>
      ) : (
        <div className="page-stack">
          <section className="ops-band" aria-labelledby="estoque-agora">
            <div className="ops-band-head">
              <h2 id="estoque-agora" className="ops-band-title">
                Estoque agora
              </h2>
              <p className="ops-band-note">Bar + Cozinha</p>
            </div>
            <div className="ops-band-grid">
              <div className="ops-band-metric">
                <span className="ops-band-value">
                  {formatInteger(totalProducts)}
                </span>
                <span className="ops-band-label">Produtos cadastrados</span>
              </div>
              <div className="ops-band-metric">
                <span className="ops-band-value">
                  {formatInteger(totalUnits)}
                </span>
                <span className="ops-band-label">Unidades em estoque</span>
              </div>
              <div className="ops-band-metric">
                <span className="ops-band-value">
                  {formatInteger(
                    data.productsBar.reduce(
                      (sum, product) => sum + product.quantity,
                      0,
                    ),
                  )}
                </span>
                <span className="ops-band-label">Bar · saldo</span>
              </div>
              <div className="ops-band-metric">
                <span className="ops-band-value">
                  {formatInteger(
                    data.productsCozinha.reduce(
                      (sum, product) => sum + product.quantity,
                      0,
                    ),
                  )}
                </span>
                <span className="ops-band-label">Cozinha · saldo</span>
              </div>
            </div>
          </section>

          {isAdmin && (
            <>
              <div className="stat-grid">
                <StatCard
                  label="Revisões de consumo pendentes"
                  value={formatInteger(pendingReviewsTotal)}
                  tone="amber"
                />
                <StatCard
                  label="Fechamentos pendentes"
                  value={formatInteger(data.pendingSales.length)}
                  tone="amber"
                />
                <StatCard
                  label="Vendas validadas no mês"
                  value={formatBRL(dashboard?.validatedSales)}
                  tone="success"
                />
              </div>

              <div className="section-grid">
                <Card>
                  <div className="panel-head">
                    <div>
                      <p className="panel-kicker">Aprovações</p>
                      <h2 className="panel-title">Consumo interno pendente</h2>
                    </div>
                    <Badge kind="pending">
                      {formatInteger(pendingReviewsTotal)}
                    </Badge>
                  </div>
                  <div className="panel-body">
                    <div className="summary-list">
                      <div className="summary-row">
                        <span>Bar</span>
                        <span className="value">
                          {formatInteger(data.reviewsBar.length)}
                        </span>
                      </div>
                      <div className="summary-row">
                        <span>Cozinha</span>
                        <span className="value">
                          {formatInteger(data.reviewsCozinha.length)}
                        </span>
                      </div>
                    </div>
                    {pendingReviewsTotal > 0 && (
                      <Button
                        variant="ghost"
                        fullWidth
                        className="panel-action"
                        onClick={() => navigate('/aprovacoes')}
                      >
                        Revisar consumo interno
                      </Button>
                    )}
                  </div>
                </Card>

                <Card>
                  <div className="panel-head">
                    <div>
                      <p className="panel-kicker">Fechamentos</p>
                      <h2 className="panel-title">
                        Aguardando validação
                      </h2>
                    </div>
                    <Badge kind="pending">
                      {formatInteger(data.pendingSales.length)}
                    </Badge>
                  </div>
                  <div className="panel-body">
                    {data.pendingSales.length === 0 ? (
                      <EmptyState title="Nenhum fechamento pendente" />
                    ) : (
                      <>
                        <div className="summary-list">
                          {data.pendingSales.slice(0, 5).map((sale) => (
                            <div key={sale.id} className="summary-row">
                              <span>{formatTableLabel(sale.tableName)}</span>
                              <span className="value">
                                {formatBRL(sale.total)}
                              </span>
                            </div>
                          ))}
                        </div>
                        {data.pendingSales.length > 5 && (
                          <p className="field-hint panel-note">
                            Mais{' '}
                            {formatInteger(data.pendingSales.length - 5)}{' '}
                            fechamentos aguardando.
                          </p>
                        )}
                        <Button
                          variant="ghost"
                          fullWidth
                          className="panel-action"
                          onClick={() => navigate('/aprovacoes')}
                        >
                          Validar fechamentos
                        </Button>
                      </>
                    )}
                  </div>
                </Card>
              </div>

              <div className="section-grid">
                <Card>
                  <div className="panel-head">
                    <div>
                      <p className="panel-kicker">
                        Competência e caixa
                      </p>
                      <h2 className="panel-title">Financeiro do mês</h2>
                    </div>
                  </div>
                  <div className="panel-body">
                    {dashboard ? (
                      <div className="summary-list">
                        <div className="summary-row">
                          <span>Receitas por competência</span>
                          <span className="value">
                            {formatBRL(dashboard.competenceReceipts)}
                          </span>
                        </div>
                        <div className="summary-row">
                          <span>Despesas por competência</span>
                          <span className="value">
                            {formatBRL(dashboard.competencePayments)}
                          </span>
                        </div>
                        <div className="summary-row">
                          <span>Entradas realizadas</span>
                          <span className="value">
                            {formatBRL(dashboard.cashInflows)}
                          </span>
                        </div>
                        <div className="summary-row">
                          <span>Saídas realizadas</span>
                          <span className="value">
                            {formatBRL(dashboard.cashOutflows)}
                          </span>
                        </div>
                        <div
                          className={[
                            'summary-row',
                            'is-highlight',
                            dashboard.cashInflows - dashboard.cashOutflows > 0
                              ? 'is-positive'
                              : dashboard.cashInflows - dashboard.cashOutflows < 0
                                ? 'is-danger'
                                : '',
                          ]
                            .filter(Boolean)
                            .join(' ')}
                        >
                          <span>Saldo líquido em caixa (entradas − saídas)</span>
                          <span className="value">
                            {formatBRL(
                              dashboard.cashInflows - dashboard.cashOutflows,
                            )}
                          </span>
                        </div>
                        <div className="summary-row">
                          <span>
                            Vendas pendentes ({dashboard.pendingSalesCount})
                          </span>
                          <span className="value">
                            {formatBRL(dashboard.pendingSales)}
                          </span>
                        </div>
                      </div>
                    ) : (
                      <EmptyState title="Sem dados do dashboard financeiro" />
                    )}
                  </div>
                </Card>

                <Card>
                  <div className="panel-head">
                    <div>
                      <p className="panel-kicker">Vencimentos</p>
                      <h2 className="panel-title">Saldos em aberto</h2>
                    </div>
                  </div>
                  <div className="panel-body">
                    {dashboard ? (
                      <div className="summary-list">
                        <div
                          className={
                            dashboard.overdueReceivables > 0
                              ? 'summary-row is-danger'
                              : 'summary-row'
                          }
                        >
                          <span>Recebíveis vencidos</span>
                          <span className="value">
                            {formatBRL(dashboard.overdueReceivables)}
                          </span>
                        </div>
                        <div
                          className={
                            dashboard.overduePayables > 0
                              ? 'summary-row is-danger'
                              : 'summary-row'
                          }
                        >
                          <span>Pagáveis vencidos</span>
                          <span className="value">
                            {formatBRL(dashboard.overduePayables)}
                          </span>
                        </div>
                        <div className="summary-row">
                          <span>A receber em aberto</span>
                          <span className="value">
                            {formatBRL(dashboard.receivablesOutstanding)}
                          </span>
                        </div>
                        <div className="summary-row">
                          <span>A pagar em aberto</span>
                          <span className="value">
                            {formatBRL(dashboard.payablesOutstanding)}
                          </span>
                        </div>
                      </div>
                    ) : (
                      <EmptyState title="Sem dados de vencimentos" />
                    )}
                  </div>
                </Card>
              </div>
            </>
          )}
        </div>
      )}
    </div>
  )
}
