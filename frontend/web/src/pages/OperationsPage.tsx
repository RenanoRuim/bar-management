import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type FormEvent,
} from 'react'
import {
  addOrderItem,
  closeDiningOrder,
  createDiningOrder,
  createOperationId,
  createTable,
  deactivateTable,
  getActiveOrders,
  getFinanceEntries,
  getMenuDishes,
  getPendingSales,
  getSectorProducts,
  getTables,
  reduceOrderItem,
  registerFinancePayment,
  reviewSale,
  type DiningOrder,
  type MenuDish,
  type OrderItem,
  type PaymentMethod,
  type Product,
  type RestaurantTable,
  type Sale,
  type StockSector,
} from '../api/products'
import {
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
  ProductFilterBar,
  ProductThumb,
  type DataTableColumn,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { useAuth } from '../context/AuthContext'
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import {
  formatBRL,
  formatDateTimeSaoPaulo,
  formatElapsedSince,
  formatInteger,
  formatTableLabel,
} from '../lib/format'
import {
  LOW_STOCK_THRESHOLD,
  filterProducts,
  matchesSearchQuery,
  type ProductCategoryFilter,
} from '../lib/productFilter'

const STOCK_SECTOR: StockSector = 'Bar'
const QUICK_REDUCE_REASONS = [
  'Erro de lançamento',
  'Desistência do cliente',
  'Troca de item',
] as const

const CHECKOUT_PAYMENT_METHODS: Array<{ value: PaymentMethod; label: string }> = [
  { value: 'PIX', label: 'PIX' },
  { value: 'Dinheiro', label: 'Dinheiro' },
  { value: 'CartaoDebito', label: 'Cartão débito' },
  { value: 'CartaoCredito', label: 'Cartão crédito' },
]

type SalonFilter = 'all' | 'occupied' | 'free'

interface Catalog {
  tables: RestaurantTable[]
  dishes: MenuDish[]
  barProducts: Product[]
  ordersByTable: Record<string, DiningOrder[]>
  pendingSales: Sale[]
}

const EMPTY_CATALOG: Catalog = {
  tables: [],
  dishes: [],
  barProducts: [],
  ordersByTable: {},
  pendingSales: [],
}

async function fetchOrdersMapBounded(
  tableList: RestaurantTable[],
  concurrency = 6,
): Promise<Record<string, DiningOrder[]>> {
  const result: Record<string, DiningOrder[]> = {}
  for (let index = 0; index < tableList.length; index += concurrency) {
    const slice = tableList.slice(index, index + concurrency)
    const entries = await Promise.all(
      slice.map(async (table) => {
        try {
          const list = await getActiveOrders(table.id)
          return [table.id, list] as const
        } catch {
          return [table.id, [] as DiningOrder[]] as const
        }
      }),
    )
    for (const [tableId, list] of entries) {
      result[tableId] = list
    }
  }
  return result
}

export default function OperationsPage() {
  const { isAdmin } = useAuth()

  const loadCatalog = useCallback(async (): Promise<Catalog> => {
    const [tables, dishes, barProducts, pendingSales] = await Promise.all([
      getTables(),
      getMenuDishes(),
      getSectorProducts(STOCK_SECTOR),
      isAdmin ? getPendingSales().catch(() => [] as Sale[]) : Promise.resolve([] as Sale[]),
    ])
    const ordersByTable = await fetchOrdersMapBounded(tables)
    return { tables, dishes, barProducts, ordersByTable, pendingSales }
  }, [isAdmin])

  const catalog = useApiResource(loadCatalog, EMPTY_CATALOG)
  const tables = catalog.data.tables

  const [selectedTableId, setSelectedTableId] = useState('')
  const [salonFilter, setSalonFilter] = useState<SalonFilter>('all')
  const [tableOrdersOverrides, setTableOrdersOverrides] = useState<
    Record<string, DiningOrder[]>
  >({})
  const [orders, setOrders] = useState<DiningOrder[]>([])
  const [selectedOrderId, setSelectedOrderId] = useState('')
  const [ordersLoading, setOrdersLoading] = useState(false)
  const [ordersError, setOrdersError] = useState('')
  const [newTableName, setNewTableName] = useState('')
  const [barQuery, setBarQuery] = useState('')
  const [barCategory, setBarCategory] =
    useState<ProductCategoryFilter>('Todas')
  const [dishQuery, setDishQuery] = useState('')
  const [itemQuantities, setItemQuantities] = useState<Record<string, number>>({})
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const [tableToDeactivate, setTableToDeactivate] =
    useState<RestaurantTable | null>(null)
  const [checkoutOrder, setCheckoutOrder] = useState<DiningOrder | null>(null)

  const [reductionTarget, setReductionTarget] = useState<OrderItem | null>(null)
  const [reductionQuantity, setReductionQuantity] = useState('1')
  const [reductionReason, setReductionReason] = useState('')
  const [reductionError, setReductionError] = useState('')

  const pendingOrderOperations = useRef(new Map<string, string>())
  const ordersRequest = useRef(0)

  const activeTableId = tables.some((table) => table.id === selectedTableId)
    ? selectedTableId
    : (tables[0]?.id ?? '')
  const selectedTable =
    tables.find((table) => table.id === activeTableId) ?? null
  const selectedOrder =
    orders.find((order) => order.id === selectedOrderId) ?? null

  const mergedOrdersByTable = useMemo(
    () => ({
      ...catalog.data.ordersByTable,
      ...tableOrdersOverrides,
    }),
    [catalog.data.ordersByTable, tableOrdersOverrides],
  )

  const pendingSalesByTable = useMemo(() => {
    const map: Record<string, Sale[]> = {}
    for (const sale of catalog.data.pendingSales) {
      map[sale.tableId] = [...(map[sale.tableId] ?? []), sale]
    }
    return map
  }, [catalog.data.pendingSales])

  const salonSummary = useMemo(() => {
    let occupiedCount = 0
    let freeCount = 0
    let openTotal = 0
    for (const table of tables) {
      const openList = mergedOrdersByTable[table.id] ?? []
      if (openList.length > 0) {
        occupiedCount += 1
        for (const order of openList) openTotal += order.total
      } else {
        freeCount += 1
      }
    }
    return { occupiedCount, freeCount, openTotal }
  }, [tables, mergedOrdersByTable])

  const visibleTables = useMemo(() => {
    if (salonFilter === 'all') return tables
    return tables.filter((table) => {
      const isOccupied = (mergedOrdersByTable[table.id]?.length ?? 0) > 0
      return salonFilter === 'occupied' ? isOccupied : !isOccupied
    })
  }, [tables, mergedOrdersByTable, salonFilter])

  const filteredBarProducts = useMemo(
    () =>
      filterProducts(catalog.data.barProducts, {
        query: barQuery,
        category: barCategory,
      }),
    [catalog.data.barProducts, barQuery, barCategory],
  )

  const filteredDishes = useMemo(
    () =>
      catalog.data.dishes.filter((dish) =>
        matchesSearchQuery(dish.name, dishQuery),
      ),
    [catalog.data.dishes, dishQuery],
  )

  const loadOrders = useCallback(
    async (tableId: string, preferredOrderId?: string) => {
      const request = ++ordersRequest.current
      setOrders([])
      setSelectedOrderId('')
      setOrdersError('')

      if (!tableId) {
        setOrdersLoading(false)
        return
      }

      setOrdersLoading(true)
      try {
        const list = await getActiveOrders(tableId)
        if (request !== ordersRequest.current) return
        setOrders(list)
        setTableOrdersOverrides((prev) => ({ ...prev, [tableId]: list }))
        setSelectedOrderId((previous) => {
          const target = preferredOrderId ?? previous
          return list.some((order) => order.id === target)
            ? target
            : (list[0]?.id ?? '')
        })
      } catch (cause) {
        if (request === ordersRequest.current) {
          setOrdersError(
            errorMessage(cause, 'Não foi possível carregar os pedidos.'),
          )
        }
      } finally {
        if (request === ordersRequest.current) setOrdersLoading(false)
      }
    },
    [],
  )

  useEffect(() => {
    void loadOrders(activeTableId)
  }, [activeTableId, loadOrders])

  function getSelectedQuantity(itemId: string, maxQuantity: number): number {
    const safeMax = Math.max(1, maxQuantity)
    const raw = itemQuantities[itemId] ?? 1
    return Math.min(safeMax, Math.max(1, raw))
  }

  function updateSelectedQuantity(
    itemId: string,
    nextQuantity: number,
    maxQuantity: number,
  ) {
    const safeMax = Math.max(1, maxQuantity)
    const clamped = Math.min(safeMax, Math.max(1, nextQuantity))
    setItemQuantities((prev) => ({ ...prev, [itemId]: clamped }))
  }

  function selectTable(tableId: string) {
    setActionError('')
    setNotice('')
    setSelectedTableId(tableId)
  }

  async function addRestaurantTable(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const name = newTableName.trim()
    if (!name) return
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      const table = await createTable(name)
      setNewTableName('')
      await catalog.reload()
      setSelectedTableId(table.id)
      setNotice(`Mesa ${table.name} criada.`)
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível criar a mesa.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function confirmDeactivateTable() {
    if (!tableToDeactivate) return
    const target = tableToDeactivate
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      await deactivateTable(target.id)
      setNotice(`Mesa ${target.name} inativada.`)
      await catalog.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível inativar a mesa.'),
      )
    } finally {
      setBusy(false)
      setTableToDeactivate(null)
    }
  }

  async function startDiningOrder() {
    if (!activeTableId) return
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      const order = await createDiningOrder(activeTableId)
      await loadOrders(activeTableId, order.id)
      setSelectedOrderId(order.id)
      setNotice(`Pedido aberto para a mesa ${order.tableName}.`)
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível abrir o pedido.'),
      )
    } finally {
      setBusy(false)
    }
  }

  function operationKey(
    type: 'product' | 'dish',
    itemId: string,
    quantity: number,
  ) {
    return `${selectedOrderId}:${type}:${itemId}:${quantity}`
  }

  async function addItemToOrder(
    item: {
      productId?: string
      menuDishId?: string
    },
    quantity: number,
  ) {
    if (!selectedOrderId || quantity < 1) return
    const type = item.productId ? 'product' : 'dish'
    const itemId = item.productId ?? item.menuDishId!
    const key = operationKey(type, itemId, quantity)
    let operationId = pendingOrderOperations.current.get(key)
    if (!operationId) {
      operationId = createOperationId()
      pendingOrderOperations.current.set(key, operationId)
    }

    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      await addOrderItem(selectedOrderId, {
        ...item,
        quantity,
        operationId,
      })
      pendingOrderOperations.current.delete(key)
      setItemQuantities((prev) => ({ ...prev, [itemId]: 1 }))
      await Promise.all([
        loadOrders(activeTableId, selectedOrderId),
        item.productId ? catalog.reload() : Promise.resolve(),
      ])
      setNotice(
        quantity === 1
          ? '1 unidade adicionada ao pedido.'
          : `${formatInteger(quantity)} unidades adicionadas ao pedido.`,
      )
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível adicionar o item.'),
      )
    } finally {
      setBusy(false)
    }
  }

  function openReductionDialog(item: OrderItem) {
    setActionError('')
    setNotice('')
    setReductionTarget(item)
    setReductionQuantity('1')
    setReductionReason('')
    setReductionError('')
  }

  async function submitReduction(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!selectedOrderId || !reductionTarget) return

    const qty = Number(reductionQuantity)
    if (
      !Number.isInteger(qty) ||
      qty < 1 ||
      qty > reductionTarget.quantityRemaining
    ) {
      setReductionError(
        `Informe uma quantidade inteira entre 1 e ${reductionTarget.quantityRemaining}.`,
      )
      return
    }

    const trimmedReason = reductionReason.trim()
    if (trimmedReason.length < 3) {
      setReductionError('Informe o motivo da redução (mínimo 3 caracteres).')
      return
    }

    const key = `${selectedOrderId}:reduce:${reductionTarget.id}:${qty}:${trimmedReason}`
    let operationId = pendingOrderOperations.current.get(key)
    if (!operationId) {
      operationId = createOperationId()
      pendingOrderOperations.current.set(key, operationId)
    }

    setBusy(true)
    setReductionError('')
    setActionError('')
    setNotice('')
    try {
      await reduceOrderItem(
        selectedOrderId,
        reductionTarget.id,
        qty,
        operationId,
        trimmedReason,
      )
      pendingOrderOperations.current.delete(key)
      setReductionTarget(null)
      await loadOrders(activeTableId, selectedOrderId)
      setNotice(
        'Quantidade reduzida; o histórico foi preservado e o estoque não foi reposto.',
      )
    } catch (cause) {
      setReductionError(
        errorMessage(cause, 'Não foi possível reduzir o item.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function closeCurrentOrder() {
    if (!selectedOrder) return
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      await closeDiningOrder(selectedOrder.id)
      setSelectedOrderId('')
      await Promise.all([
        loadOrders(activeTableId, ''),
        isAdmin ? catalog.reload() : Promise.resolve(),
      ])
      setNotice('Conta fechada e enviada para validação do Admin.')
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível fechar a conta.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function completeQuickCheckout(payload: {
    order: DiningOrder
    amount: number
    method: PaymentMethod
    note?: string
  }) {
    const { order, amount, method, note } = payload
    const methodText =
      CHECKOUT_PAYMENT_METHODS.find((item) => item.value === method)?.label ??
      method

    setBusy(true)
    setActionError('')
    setNotice('')

    let closedSale: Sale
    try {
      closedSale = await closeDiningOrder(order.id)
    } catch (cause) {
      setBusy(false)
      throw cause
    }

    try {
      await reviewSale(
        closedSale.id,
        true,
        'Fechamento e recebimento direto no caixa',
      )
    } catch (cause) {
      setSelectedOrderId('')
      setCheckoutOrder(null)
      await Promise.all([loadOrders(activeTableId, ''), catalog.reload()])
      setActionError(
        `${errorMessage(cause, 'Falha ao validar automaticamente.')} A conta já foi fechada e está salva em Aprovações para concluir a validação.`,
      )
      setBusy(false)
      return
    }

    try {
      const receivables = await getFinanceEntries('Receber')
      const entry = receivables.find((item) => item.saleId === closedSale.id)
      if (!entry) {
        throw new Error('Título a receber da venda não localizado.')
      }
      await registerFinancePayment(
        entry.id,
        amount,
        method,
        new Date().toISOString(),
        note,
      )
    } catch (cause) {
      setSelectedOrderId('')
      setCheckoutOrder(null)
      await Promise.all([loadOrders(activeTableId, ''), catalog.reload()])
      setActionError(
        `${errorMessage(cause, 'Falha ao registrar a baixa do pagamento.')} A conta foi fechada e validada; registre o recebimento em Financeiro -> A receber.`,
      )
      setBusy(false)
      return
    }

    setSelectedOrderId('')
    setCheckoutOrder(null)
    await Promise.all([loadOrders(activeTableId, ''), catalog.reload()])
    const isFull = Math.abs(amount - order.total) < 0.005
    setNotice(
      isFull
        ? `Conta de ${formatTableLabel(order.tableName)} fechada, validada e recebida (${formatBRL(amount)} via ${methodText}).`
        : `Conta de ${formatTableLabel(order.tableName)} fechada e validada com recebimento parcial de ${formatBRL(amount)} (${methodText}). O restante ficou em Contas a receber.`,
    )
    setBusy(false)
  }

  const orderColumns: DataTableColumn<OrderItem>[] = [
    {
      key: 'name',
      header: 'Item',
      cell: (item) => (
        <>
          <span>{item.name}</span>
          {item.adjustments.length > 0 && (
            <span className="row-note">
              {item.adjustments
                .map(
                  (adjustment) =>
                    `Correção: ${adjustment.quantityDelta} · ${adjustment.reason}`,
                )
                .join('; ')}
            </span>
          )}
        </>
      ),
    },
    {
      key: 'quantity',
      header: 'Qtd',
      mobileLabel: 'Quantidade',
      align: 'right',
      cell: (item) => formatInteger(item.quantityRemaining),
    },
    {
      key: 'unitPrice',
      header: 'Unitário',
      align: 'right',
      cell: (item) => formatBRL(item.unitPrice),
    },
    {
      key: 'subtotal',
      header: 'Subtotal',
      align: 'right',
      cell: (item) => formatBRL(item.subtotal),
    },
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (item) => (
        <Button
          variant="ghost"
          size="small"
          onClick={() => openReductionDialog(item)}
          disabled={busy || item.quantityRemaining <= 0}
        >
          Ajustar qtd.
        </Button>
      ),
    },
  ]

  return (
    <div>
      <PageHeader
        eyebrow="Operação"
        title="Mapa do salão e pedidos"
        intro="Acompanhe mesas livres e ocupadas, lance itens na comanda e feche a conta para validação do Admin."
        actions={
          <Button
            variant="ghost"
            iconOnly
            aria-label="Atualizar salão e catálogo"
            title="Atualizar salão e catálogo"
            onClick={() => {
              setTableOrdersOverrides({})
              void catalog.reload()
              if (activeTableId) void loadOrders(activeTableId, selectedOrderId)
            }}
            disabled={catalog.loading || ordersLoading || busy}
          >
            <Icon name="refresh" />
          </Button>
        }
      />

      {actionError && <Alert kind="error">{actionError}</Alert>}
      {notice && <Alert kind="success">{notice}</Alert>}
      {catalog.error && (
        <>
          <Alert kind="error">{catalog.error}</Alert>
          <div className="inline-actions spaced">
            <Button variant="ghost" onClick={() => void catalog.reload()}>
              Recarregar mesas e catálogo
            </Button>
          </div>
        </>
      )}

      <div className="operations-layout">
        <Card className="operations-tables">
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Mapa do salão</p>
              <h2 className="panel-title">Mesas</h2>
            </div>
            <Badge>{formatInteger(tables.length)}</Badge>
          </div>
          <div className="panel-body">
            {tables.length > 0 && (
              <>
                <div className="salon-summary">
                  <span>
                    <strong>{formatInteger(salonSummary.occupiedCount)}</strong>{' '}
                    ocupada(s) ·{' '}
                    <strong>{formatInteger(salonSummary.freeCount)}</strong>{' '}
                    livre(s)
                  </span>
                  <span className="salon-summary-total">
                    {formatBRL(salonSummary.openTotal)}
                  </span>
                </div>

                <div
                  className="salon-filter-row"
                  role="group"
                  aria-label="Filtrar mesas por status"
                >
                  {(
                    [
                      { value: 'all', label: `Todas (${tables.length})` },
                      {
                        value: 'occupied',
                        label: `Ocupadas (${salonSummary.occupiedCount})`,
                      },
                      {
                        value: 'free',
                        label: `Livres (${salonSummary.freeCount})`,
                      },
                    ] as const
                  ).map((filterOption) => (
                    <button
                      key={filterOption.value}
                      type="button"
                      className="filter-chip"
                      aria-pressed={salonFilter === filterOption.value}
                      onClick={() => setSalonFilter(filterOption.value)}
                    >
                      {filterOption.label}
                    </button>
                  ))}
                </div>
              </>
            )}

            {isAdmin && (
              <form className="table-form" onSubmit={addRestaurantTable}>
                <FormField id="nova-mesa" label="Nova mesa">
                  <input
                    className="input"
                    type="text"
                    value={newTableName}
                    onChange={(event) => setNewTableName(event.target.value)}
                    placeholder="Ex.: Mesa 07 ou Balcão 03"
                    maxLength={60}
                  />
                </FormField>
                <Button
                  type="submit"
                  variant="forest"
                  disabled={busy || !newTableName.trim()}
                >
                  Criar
                </Button>
              </form>
            )}

            {catalog.loading && tables.length === 0 ? (
              <LoadingState />
            ) : tables.length === 0 ? (
              <EmptyState
                title="Nenhuma mesa cadastrada"
                description={
                  isAdmin
                    ? 'Cadastre uma mesa para abrir o primeiro pedido.'
                    : 'Solicite ao Admin que cadastre uma mesa.'
                }
              />
            ) : visibleTables.length === 0 ? (
              <EmptyState
                title="Nenhuma mesa neste filtro"
                description="Altere o filtro acima para visualizar todas as mesas do salão."
              />
            ) : (
              <div className="salon-grid">
                {visibleTables.map((table) => {
                  const tableOrders = mergedOrdersByTable[table.id] ?? []
                  const tablePendingSales = pendingSalesByTable[table.id] ?? []
                  const isOccupied = tableOrders.length > 0
                  const hasPendingSale = !isOccupied && tablePendingSales.length > 0
                  const tableTotal = tableOrders.reduce(
                    (sum, order) => sum + order.total,
                    0,
                  )
                  const oldestCreatedAt = tableOrders.reduce<string | null>(
                    (oldest, order) =>
                      !oldest || order.createdAtUtc < oldest
                        ? order.createdAtUtc
                        : oldest,
                    null,
                  )
                  const itemCount = tableOrders.reduce(
                    (sum, order) =>
                      sum +
                      order.items.reduce(
                        (acc, item) => acc + item.quantityRemaining,
                        0,
                      ),
                    0,
                  )
                  const pendingSaleTotal = tablePendingSales.reduce(
                    (sum, sale) => sum + sale.total,
                    0,
                  )

                  return (
                    <button
                      key={table.id}
                      type="button"
                      className={[
                        'salon-card',
                        isOccupied
                          ? 'is-occupied'
                          : hasPendingSale
                            ? 'is-pending-review'
                            : 'is-free',
                      ].join(' ')}
                      aria-pressed={activeTableId === table.id}
                      onClick={() => selectTable(table.id)}
                      disabled={busy}
                    >
                      <div className="salon-card-top">
                        <span className="salon-card-name">{table.name}</span>
                        <span className="salon-dot" aria-hidden="true" />
                      </div>

                      <div>
                        {isOccupied ? (
                          <Badge kind="aberto">Ocupada</Badge>
                        ) : hasPendingSale ? (
                          <Badge kind="pending">Em validação</Badge>
                        ) : (
                          <Badge kind="fechado">Livre</Badge>
                        )}
                      </div>

                      <div className="salon-card-bottom">
                        {isOccupied ? (
                          <>
                            <span className="salon-card-amount">
                              {formatBRL(tableTotal)}
                            </span>
                            <div className="salon-card-meta">
                              <span>
                                {formatElapsedSince(oldestCreatedAt)}
                              </span>
                              <span>
                                {tableOrders.length > 1
                                  ? `${tableOrders.length} contas`
                                  : `${formatInteger(itemCount)} un.`}
                              </span>
                            </div>
                          </>
                        ) : hasPendingSale ? (
                          <>
                            <span className="salon-card-amount">
                              {formatBRL(pendingSaleTotal)}
                            </span>
                            <div className="salon-card-meta">
                              <span>Conta fechada</span>
                            </div>
                          </>
                        ) : (
                          <span className="salon-card-amount">Disponível</span>
                        )}
                      </div>
                    </button>
                  )
                })}
              </div>
            )}
          </div>
        </Card>

        <Card>
          {!activeTableId ? (
            <div className="panel-body">
              <EmptyState
                title="Escolha uma mesa para começar"
                description={
                  isAdmin
                    ? 'Cadastre a primeira mesa na coluna ao lado.'
                    : 'Solicite ao Admin que cadastre uma mesa.'
                }
              />
            </div>
          ) : ordersLoading ? (
            <div className="panel-body">
              <LoadingState />
            </div>
          ) : ordersError ? (
            <div className="panel-body">
              <Alert kind="error">{ordersError}</Alert>
              <div className="inline-actions">
                <Button
                  variant="ghost"
                  onClick={() => void loadOrders(activeTableId)}
                >
                  Tentar novamente
                </Button>
              </div>
            </div>
          ) : selectedOrder ? (
            <>
              <div className="order-head">
                <div>
                  <p className="panel-kicker">Pedido aberto</p>
                  <h2>{formatTableLabel(selectedOrder.tableName)}</h2>
                  <p className="field-hint">
                    Aberto em{' '}
                    {formatDateTimeSaoPaulo(selectedOrder.createdAtUtc)} · há{' '}
                    {formatElapsedSince(selectedOrder.createdAtUtc)}
                  </p>
                </div>
                <div className="order-picker">
                  <Button
                    variant="ghost"
                    size="small"
                    onClick={() => void startDiningOrder()}
                    disabled={busy}
                  >
                    + Nova comanda
                  </Button>
                  {orders.length > 1 && (
                    <>
                      <label htmlFor="pedido-ativo">Pedido</label>
                      <select
                        id="pedido-ativo"
                        className="input input-inline"
                        value={selectedOrderId}
                        onChange={(event) =>
                          setSelectedOrderId(event.target.value)
                        }
                        disabled={busy}
                      >
                        {orders.map((order, index) => (
                          <option key={order.id} value={order.id}>
                            #{index + 1} ·{' '}
                            {formatDateTimeSaoPaulo(order.createdAtUtc)}
                          </option>
                        ))}
                      </select>
                    </>
                  )}
                  <span className="order-total">
                    {formatBRL(selectedOrder.total)}
                  </span>
                </div>
              </div>

              {selectedOrder.items.length === 0 ? (
                <div className="panel-body">
                  <EmptyState
                    title="Pedido sem itens"
                    description="Adicione produtos do Bar ou pratos do catálogo abaixo."
                  />
                </div>
              ) : (
                <div className="panel-body tight">
                  <DataTable
                    columns={orderColumns}
                    rows={selectedOrder.items}
                    rowKey={(item) => item.id}
                    caption={`Itens do pedido da mesa ${selectedOrder.tableName}`}
                  />
                </div>
              )}

              <div className="order-footer">
                <div>
                  <span className="panel-kicker">Total atual</span>
                  <div className="order-total">
                    {formatBRL(selectedOrder.total)}
                  </div>
                  <p className="field-hint">
                    {isAdmin
                      ? 'Feche e registre o pagamento agora ou envie para revisão.'
                      : 'A conta é enviada para validação do Admin.'}
                  </p>
                </div>
                {isAdmin ? (
                  <div className="order-footer-actions">
                    <Button
                      variant="ghost"
                      onClick={() => void closeCurrentOrder()}
                      disabled={busy || selectedOrder.total <= 0}
                    >
                      {busy ? 'Processando…' : 'Fechar p/ revisão'}
                    </Button>
                    <Button
                      variant="forest"
                      onClick={() => setCheckoutOrder(selectedOrder)}
                      disabled={busy || selectedOrder.total <= 0}
                    >
                      Fechar e receber
                    </Button>
                  </div>
                ) : (
                  <Button
                    variant="forest"
                    onClick={() => void closeCurrentOrder()}
                    disabled={busy || selectedOrder.total <= 0}
                  >
                    {busy ? 'Processando…' : 'Fechar conta'}
                  </Button>
                )}
              </div>

              <div className="panel-body">
                <div className="catalog-grid">
                  <div className="catalog">
                    <div className="catalog-head">
                      <h3 className="catalog-title">Produtos do Bar</h3>
                      <span className="catalog-note">baixa ao adicionar</span>
                    </div>
                    {catalog.data.barProducts.length > 0 && (
                      <ProductFilterBar
                        idPrefix="ops-bar"
                        compact
                        query={barQuery}
                        onQueryChange={setBarQuery}
                        placeholder="Buscar no Bar (ex.: coca, água)…"
                        showCategories
                        category={barCategory}
                        onCategoryChange={setBarCategory}
                        totalCount={catalog.data.barProducts.length}
                        filteredCount={filteredBarProducts.length}
                      />
                    )}
                    {catalog.data.barProducts.length === 0 ? (
                      <p className="catalog-message">
                        Nenhum produto ativo do Bar.
                      </p>
                    ) : filteredBarProducts.length === 0 ? (
                      <p className="catalog-message">
                        Nenhum produto do Bar corresponde à busca ou categoria.
                      </p>
                    ) : (
                      <div className="catalog-list">
                        {filteredBarProducts.map((product) => {
                          const qty = getSelectedQuantity(
                            product.id,
                            product.quantity,
                          )
                          return (
                            <div className="catalog-row" key={product.id}>
                              <div className="catalog-row-media">
                                <ProductThumb
                                  name={product.name}
                                  imageUrl={product.imageUrl}
                                  type={product.type}
                                  sector="Bar"
                                  size="sm"
                                />
                                <div className="catalog-row-main">
                                  <div className="catalog-row-name">
                                    {product.name}
                                  </div>
                                  <div className="catalog-row-meta">
                                    {product.type ? `${product.type} · ` : ''}
                                    saldo {formatInteger(product.quantity)}
                                    {product.quantity <= 0
                                      ? ' (esgotado)'
                                      : product.quantity <= LOW_STOCK_THRESHOLD
                                        ? ' (baixo)'
                                        : ''}{' '}
                                    · {formatBRL(product.salePrice)}
                                  </div>
                                </div>
                              </div>
                              <div className="row-actions">
                                <Button
                                  variant="ghost"
                                  size="small"
                                  aria-label={`Diminuir quantidade de ${product.name}`}
                                  onClick={() =>
                                    updateSelectedQuantity(
                                      product.id,
                                      qty - 1,
                                      product.quantity,
                                    )
                                  }
                                  disabled={busy || product.quantity < 1 || qty <= 1}
                                >
                                  −
                                </Button>
                                <span className="mono">{qty}</span>
                                <Button
                                  variant="ghost"
                                  size="small"
                                  aria-label={`Aumentar quantidade de ${product.name}`}
                                  onClick={() =>
                                    updateSelectedQuantity(
                                      product.id,
                                      qty + 1,
                                      product.quantity,
                                    )
                                  }
                                  disabled={
                                    busy ||
                                    product.quantity < 1 ||
                                    qty >= product.quantity
                                  }
                                >
                                  +
                                </Button>
                                <Button
                                  variant="ghost"
                                  size="small"
                                  onClick={() =>
                                    void addItemToOrder(
                                      { productId: product.id },
                                      qty,
                                    )
                                  }
                                  disabled={busy || product.quantity < 1}
                                >
                                  Adicionar ({qty})
                                </Button>
                              </div>
                            </div>
                          )
                        })}
                      </div>
                    )}
                  </div>

                  <div className="catalog">
                    <div className="catalog-head">
                      <h3 className="catalog-title">Pratos</h3>
                      <span className="catalog-note">
                        sem baixa na Cozinha
                      </span>
                    </div>
                    {catalog.data.dishes.length > 0 && (
                      <ProductFilterBar
                        idPrefix="ops-dishes"
                        compact
                        query={dishQuery}
                        onQueryChange={setDishQuery}
                        placeholder="Buscar prato por nome…"
                        totalCount={catalog.data.dishes.length}
                        filteredCount={filteredDishes.length}
                      />
                    )}
                    {catalog.data.dishes.length === 0 ? (
                      <p className="catalog-message">
                        Nenhum prato cadastrado no catálogo.
                      </p>
                    ) : filteredDishes.length === 0 ? (
                      <p className="catalog-message">
                        Nenhum prato corresponde à busca.
                      </p>
                    ) : (
                      <div className="catalog-list">
                        {filteredDishes.map((dish) => {
                          const qty = getSelectedQuantity(dish.id, 99)
                          return (
                            <div className="catalog-row" key={dish.id}>
                              <div className="catalog-row-main">
                                <div className="catalog-row-name">
                                  {dish.name}
                                </div>
                                <div className="catalog-row-meta">
                                  {formatBRL(dish.salePrice)}
                                </div>
                              </div>
                              <div className="row-actions">
                                <Button
                                  variant="ghost"
                                  size="small"
                                  aria-label={`Diminuir quantidade de ${dish.name}`}
                                  onClick={() =>
                                    updateSelectedQuantity(dish.id, qty - 1, 99)
                                  }
                                  disabled={busy || qty <= 1}
                                >
                                  −
                                </Button>
                                <span className="mono">{qty}</span>
                                <Button
                                  variant="ghost"
                                  size="small"
                                  aria-label={`Aumentar quantidade de ${dish.name}`}
                                  onClick={() =>
                                    updateSelectedQuantity(dish.id, qty + 1, 99)
                                  }
                                  disabled={busy || qty >= 99}
                                >
                                  +
                                </Button>
                                <Button
                                  variant="ghost"
                                  size="small"
                                  onClick={() =>
                                    void addItemToOrder(
                                      { menuDishId: dish.id },
                                      qty,
                                    )
                                  }
                                  disabled={busy}
                                >
                                  Adicionar ({qty})
                                </Button>
                              </div>
                            </div>
                          )
                        })}
                      </div>
                    )}
                  </div>
                </div>
              </div>
            </>
          ) : (
            <div className="panel-body">
              <EmptyState
                title={`${formatTableLabel(selectedTable?.name)} está livre`}
                description="Abra um pedido para começar a lançar bebidas e pratos nesta mesa."
                action={
                  <div className="inline-actions">
                    <Button
                      variant="forest"
                      onClick={() => void startDiningOrder()}
                      disabled={busy}
                    >
                      {busy ? 'Abrindo…' : 'Abrir pedido'}
                    </Button>
                    {isAdmin && selectedTable && (
                      <Button
                        variant="ghost"
                        onClick={() => setTableToDeactivate(selectedTable)}
                        disabled={busy}
                      >
                        Inativar mesa
                      </Button>
                    )}
                  </div>
                }
              />
            </div>
          )}
        </Card>
      </div>

      <ConfirmDialog
        open={Boolean(tableToDeactivate)}
        title="Inativar mesa"
        description={`Inativar a mesa "${tableToDeactivate?.name ?? ''}"? Uma mesa com pedido aberto não pode ser inativada.`}
        confirmLabel="Inativar mesa"
        tone="danger"
        busy={busy}
        onConfirm={() => void confirmDeactivateTable()}
        onClose={() => setTableToDeactivate(null)}
      />

      {checkoutOrder && (
        <QuickCheckoutDialog
          order={checkoutOrder}
          busy={busy}
          onConfirm={(amount, method, note) =>
            completeQuickCheckout({
              order: checkoutOrder,
              amount,
              method,
              note,
            })
          }
          onClose={() => setCheckoutOrder(null)}
        />
      )}

      {reductionTarget && (
        <Dialog
          open
          title="Reduzir item do pedido"
          onClose={busy ? () => undefined : () => setReductionTarget(null)}
        >
          <p className="dialog-context">
            <strong>{reductionTarget.name}</strong>
            <span>
              Quantidade restante atual:{' '}
              {formatInteger(reductionTarget.quantityRemaining)}
            </span>
          </p>
          <form onSubmit={submitReduction}>
            <FormField
              id="reducao-quantidade"
              label="Quantidade a reduzir"
              hint="A redução é registrada no histórico e não repõe estoque automaticamente."
            >
              <input
                type="number"
                min={1}
                max={reductionTarget.quantityRemaining}
                step={1}
                value={reductionQuantity}
                onChange={(event) => setReductionQuantity(event.target.value)}
                disabled={busy}
                required
              />
            </FormField>

            <div className="inline-actions spaced">
              {QUICK_REDUCE_REASONS.map((preset) => (
                <Button
                  key={preset}
                  variant="ghost"
                  size="small"
                  onClick={() => setReductionReason(preset)}
                  disabled={busy}
                >
                  {preset}
                </Button>
              ))}
            </div>

            <FormField id="reducao-motivo" label="Motivo da redução">
              <textarea
                value={reductionReason}
                onChange={(event) => setReductionReason(event.target.value)}
                placeholder="Informe ou selecione acima o motivo da redução"
                disabled={busy}
                required
              />
            </FormField>

            {reductionError && (
              <p className="field-error" role="alert">
                {reductionError}
              </p>
            )}

            <div className="dialog-actions">
              <Button
                variant="ghost"
                onClick={() => setReductionTarget(null)}
                disabled={busy}
              >
                Cancelar
              </Button>
              <Button
                variant="danger"
                type="submit"
                disabled={busy || !reductionReason.trim()}
              >
                {busy ? 'Registrando…' : 'Confirmar redução'}
              </Button>
            </div>
          </form>
        </Dialog>
      )}
    </div>
  )
}

function QuickCheckoutDialog({
  order,
  busy,
  onConfirm,
  onClose,
}: {
  order: DiningOrder
  busy: boolean
  onConfirm: (
    amount: number,
    method: PaymentMethod,
    note?: string,
  ) => Promise<void>
  onClose: () => void
}) {
  const [method, setMethod] = useState<PaymentMethod>('PIX')
  const [amount, setAmount] = useState(() => order.total.toFixed(2))
  const [cashTendered, setCashTendered] = useState('')
  const [note, setNote] = useState('')
  const [error, setError] = useState('')

  const totalUnits = order.items.reduce(
    (sum, item) => sum + item.quantityRemaining,
    0,
  )
  const parsedAmount = Number(amount)
  const parsedCash = Number(cashTendered)
  const cashChange =
    method === 'Dinheiro' &&
    Number.isFinite(parsedAmount) &&
    parsedAmount > 0 &&
    Number.isFinite(parsedCash) &&
    parsedCash > parsedAmount
      ? parsedCash - parsedAmount
      : 0

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Informe um valor recebido maior que zero.')
      return
    }
    if (parsedAmount > order.total + 0.001) {
      setError(
        'O valor registrado no pagamento não pode superar o total da conta. Para dinheiro com troco, use o campo de cálculo de troco abaixo.',
      )
      return
    }
    if (
      method === 'Dinheiro' &&
      cashTendered.trim() !== '' &&
      (!Number.isFinite(parsedCash) || parsedCash < parsedAmount - 0.001)
    ) {
      setError(
        'O valor entregue em dinheiro precisa ser igual ou maior ao valor pago agora.',
      )
      return
    }

    setError('')
    try {
      await onConfirm(parsedAmount, method, note.trim() || undefined)
    } catch (cause) {
      setError(
        errorMessage(cause, 'Não foi possível concluir o fechamento da conta.'),
      )
    }
  }

  return (
    <Dialog
      open
      title="Fechar conta e receber"
      onClose={busy ? () => undefined : onClose}
    >
      <p className="dialog-context">
        <strong>{formatTableLabel(order.tableName)}</strong>
        <span>
          Total da conta: {formatBRL(order.total)} · {formatInteger(totalUnits)}{' '}
          item(ns)
        </span>
      </p>

      <form onSubmit={handleSubmit}>
        <fieldset className="choice-group" style={{ marginBottom: 16 }}>
          <legend>Forma de pagamento</legend>
          <div className="choice-list">
            {CHECKOUT_PAYMENT_METHODS.map((option) => (
              <button
                key={option.value}
                type="button"
                className="choice"
                aria-pressed={method === option.value}
                onClick={() => setMethod(option.value)}
                disabled={busy}
              >
                {option.label}
              </button>
            ))}
          </div>
        </fieldset>

        <FormField
          id="checkout-valor"
          label="Valor recebido agora (R$)"
          hint="Preenchido com o total da mesa. Se receber apenas uma parte agora, o restante fica em aberto no Financeiro."
        >
          <input
            type="number"
            min="0.01"
            max={order.total.toFixed(2)}
            step="0.01"
            inputMode="decimal"
            value={amount}
            onChange={(event) => setAmount(event.target.value)}
            disabled={busy}
            required
          />
        </FormField>

        {method === 'Dinheiro' && (
          <div className="checkout-helper-box">
            <FormField
              id="checkout-troco"
              label="Valor entregue pelo cliente (opcional, p/ troco)"
            >
              <input
                type="number"
                min="0"
                step="0.01"
                inputMode="decimal"
                placeholder={`Ex.: ${Math.ceil(order.total / 10) * 10},00`}
                value={cashTendered}
                onChange={(event) => setCashTendered(event.target.value)}
                disabled={busy}
              />
            </FormField>
            {cashChange > 0 && (
              <div className="checkout-change-line" role="status">
                <span>Troco a devolver</span>
                <span className="checkout-change-value">
                  {formatBRL(cashChange)}
                </span>
              </div>
            )}
          </div>
        )}

        <FormField
          id="checkout-observacao"
          label="Observação do recebimento (opcional)"
        >
          <input
            type="text"
            value={note}
            onChange={(event) => setNote(event.target.value)}
            placeholder="Ex.: pago no balcão / parte 1 de 2"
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
            {busy ? 'Concluindo…' : `Confirmar ${formatBRL(Number.isFinite(parsedAmount) && parsedAmount > 0 ? parsedAmount : 0)}`}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
