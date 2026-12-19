import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import {
  addOrderItem,
  closeDiningOrder,
  createDiningOrder,
  createMenuDish,
  createTable,
  createOperationId,
  deactivateTable,
  getActiveCatalogCacheFallback,
  getActiveOrders,
  getMenuDishes,
  getSectorProducts,
  getTables,
  reduceOrderItem,
  updateMenuDish,
  type DiningOrder,
  type MenuDish,
  type Product,
  type RestaurantTable,
  type StockSector,
} from '@/api/products';
import {
  Badge,
  Banner,
  Button,
  EmptyState,
  FieldLabel,
  IconButton,
  LoadingState,
  Panel,
  Row,
  ScreenHeader,
  ScreenScroll,
  Sheet,
  TextField,
} from '@/ui/components';
import {
  formatBRL,
  formatDateTimeSaoPaulo,
  formatElapsedSince,
  formatTableLabel,
  formatTimeSaoPaulo,
  parseDecimal,
} from '@/ui/format';
import {
  LOW_STOCK_THRESHOLD,
  ProductFilterControls,
  ProductThumb,
  filterProducts,
  matchesSearchQuery,
  type ProductCategoryFilter,
} from '@/ui/productMedia';
import { colors, monoFont, radius, sizes, space } from '@/ui/theme';

type Props = {
  user: { id: string; email: string; roles: string[] } | null;
  isAdmin: boolean;
};

const STOCK_SECTOR: StockSector = 'Bar';
const QUICK_REDUCE_REASONS = [
  'Erro de lançamento',
  'Desistência do cliente',
  'Troca de item',
] as const;

type SalonFilter = 'all' | 'occupied' | 'free';

async function fetchOrdersMapBounded(
  tableList: RestaurantTable[],
  concurrency = 6,
): Promise<Record<string, DiningOrder[]>> {
  const result: Record<string, DiningOrder[]> = {};
  for (let index = 0; index < tableList.length; index += concurrency) {
    const slice = tableList.slice(index, index + concurrency);
    const entries = await Promise.all(
      slice.map(async (table) => {
        try {
          const list = await getActiveOrders(table.id);
          return [table.id, list] as const;
        } catch {
          return [table.id, [] as DiningOrder[]] as const;
        }
      }),
    );
    for (const [tableId, list] of entries) {
      result[tableId] = list;
    }
  }
  return result;
}

export default function OrdersScreen({ isAdmin }: Props) {
  const [tables, setTables] = useState<RestaurantTable[]>([]);
  const [ordersByTable, setOrdersByTable] = useState<
    Record<string, DiningOrder[]>
  >({});
  const [salonFilter, setSalonFilter] = useState<SalonFilter>('all');
  const [selectedTableId, setSelectedTableId] = useState('');
  const [orders, setOrders] = useState<DiningOrder[]>([]);
  const [selectedOrderId, setSelectedOrderId] = useState('');
  const [barProducts, setBarProducts] = useState<Product[]>([]);
  const [menuDishes, setMenuDishes] = useState<MenuDish[]>([]);
  const [barQuery, setBarQuery] = useState('');
  const [barCategory, setBarCategory] =
    useState<ProductCategoryFilter>('Todas');
  const [dishQuery, setDishQuery] = useState('');
  const [itemQuantities, setItemQuantities] = useState<Record<string, number>>({});
  const [tableSheetOpen, setTableSheetOpen] = useState(false);
  const [dishSheetOpen, setDishSheetOpen] = useState(false);
  const [newTableName, setNewTableName] = useState('');
  const [newDishName, setNewDishName] = useState('');
  const [newDishPrice, setNewDishPrice] = useState('');
  const [editingDishId, setEditingDishId] = useState<string | null>(null);
  const [tablesLoading, setTablesLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [staleCacheAt, setStaleCacheAt] = useState<string | null>(null);
  const [ordersLoading, setOrdersLoading] = useState(false);
  const [orderBusy, setOrderBusy] = useState(false);
  const [orderError, setOrderError] = useState('');
  const [orderNotice, setOrderNotice] = useState('');

  const [reductionTarget, setReductionTarget] = useState<
    DiningOrder['items'][number] | null
  >(null);
  const [reductionQty, setReductionQty] = useState(1);
  const [reductionReason, setReductionReason] = useState('');
  const [reductionError, setReductionError] = useState('');

  const pendingOrderOperations = useRef(new Map<string, string>());

  const selectedTable =
    tables.find((table) => table.id === selectedTableId) ?? null;
  const selectedOrder = orders.find((order) => order.id === selectedOrderId) ?? null;

  const salonSummary = useMemo(() => {
    let occupiedCount = 0;
    let freeCount = 0;
    let openTotal = 0;
    for (const table of tables) {
      const list = ordersByTable[table.id] ?? [];
      if (list.length > 0) {
        occupiedCount += 1;
        for (const order of list) openTotal += order.total;
      } else {
        freeCount += 1;
      }
    }
    return { occupiedCount, freeCount, openTotal };
  }, [tables, ordersByTable]);

  const visibleTables = useMemo(() => {
    if (salonFilter === 'all') return tables;
    return tables.filter((table) => {
      const occupied = (ordersByTable[table.id]?.length ?? 0) > 0;
      return salonFilter === 'occupied' ? occupied : !occupied;
    });
  }, [tables, ordersByTable, salonFilter]);

  const filteredBarProducts = useMemo(
    () =>
      filterProducts(barProducts, {
        query: barQuery,
        category: barCategory,
      }),
    [barProducts, barQuery, barCategory],
  );

  const filteredMenuDishes = useMemo(
    () =>
      menuDishes.filter((dish) => matchesSearchQuery(dish.name, dishQuery)),
    [menuDishes, dishQuery],
  );

  function getSelectedQuantity(itemId: string, maxQuantity: number): number {
    const safeMax = Math.max(1, maxQuantity);
    const raw = itemQuantities[itemId] ?? 1;
    return Math.min(safeMax, Math.max(1, raw));
  }

  function updateSelectedQuantity(
    itemId: string,
    nextQuantity: number,
    maxQuantity: number,
  ) {
    const safeMax = Math.max(1, maxQuantity);
    const clamped = Math.min(safeMax, Math.max(1, nextQuantity));
    setItemQuantities((prev) => ({ ...prev, [itemId]: clamped }));
  }

  const loadOrderTables = useCallback(async (): Promise<void> => {
    try {
      const [tableList, dishes, barInventory] = await Promise.all([
        getTables(),
        getMenuDishes(),
        getSectorProducts(STOCK_SECTOR),
      ]);
      const cacheState = getActiveCatalogCacheFallback();
      setStaleCacheAt(cacheState.Bar ?? cacheState.dish);
      const map = await fetchOrdersMapBounded(tableList);
      setTables(tableList);
      setOrdersByTable(map);
      setMenuDishes(dishes);
      setBarProducts(barInventory);
      setSelectedTableId((current) =>
        tableList.some((table) => table.id === current)
          ? current
          : tableList[0]?.id ?? '',
      );
    } catch (loadError) {
      setOrderError(
        loadError instanceof Error
          ? loadError.message
          : 'Não foi possível carregar as mesas.',
      );
    } finally {
      setTablesLoading(false);
    }
  }, []);

  const loadTableOrders = useCallback(async (tableId: string): Promise<void> => {
    if (!tableId) {
      setOrders([]);
      setSelectedOrderId('');
      return;
    }
    setOrdersLoading(true);
    try {
      const activeOrders = await getActiveOrders(tableId);
      setOrders(activeOrders);
      setOrdersByTable((prev) => ({ ...prev, [tableId]: activeOrders }));
      setSelectedOrderId((current) =>
        activeOrders.some((order) => order.id === current)
          ? current
          : activeOrders[0]?.id ?? '',
      );
    } catch (loadError) {
      setOrderError(
        loadError instanceof Error
          ? loadError.message
          : 'Não foi possível carregar os pedidos.',
      );
    } finally {
      setOrdersLoading(false);
    }
  }, []);

  useEffect(() => {
    async function load() {
      await loadOrderTables();
    }
    void load();
  }, [loadOrderTables]);

  useEffect(() => {
    if (!selectedTableId) return;
    async function load() {
      await loadTableOrders(selectedTableId);
    }
    void load();
  }, [selectedTableId, loadTableOrders]);

  async function addRestaurantTable() {
    const name = newTableName.trim();
    if (!name) return;
    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      const table = await createTable(name);
      setNewTableName('');
      setTableSheetOpen(false);
      await loadOrderTables();
      setSelectedTableId(table.id);
      setOrderNotice(`${formatTableLabel(table.name)} criada.`);
    } catch (createError) {
      setOrderError(
        createError instanceof Error
          ? createError.message
          : 'Não foi possível criar a mesa.',
      );
    } finally {
      setOrderBusy(false);
    }
  }

  async function saveDish() {
    const name = newDishName.trim();
    const price = parseDecimal(newDishPrice);
    if (!name || !Number.isFinite(price) || price <= 0) {
      setOrderError('Informe nome e preço maior que zero para o prato.');
      return;
    }

    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      if (editingDishId) {
        await updateMenuDish(editingDishId, name, price);
      } else {
        await createMenuDish(name, price);
      }
      const wasEditing = editingDishId !== null;
      setNewDishName('');
      setNewDishPrice('');
      setEditingDishId(null);
      setDishSheetOpen(false);
      await loadOrderTables();
      setOrderNotice(
        wasEditing
          ? 'Prato atualizado no catálogo.'
          : 'Prato cadastrado no catálogo.',
      );
    } catch (createError) {
      setOrderError(
        createError instanceof Error
          ? createError.message
          : 'Não foi possível salvar o prato.',
      );
    } finally {
      setOrderBusy(false);
    }
  }

  async function startDiningOrder() {
    if (!selectedTableId) return;
    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      const order = await createDiningOrder(selectedTableId);
      setSelectedOrderId(order.id);
      await loadTableOrders(selectedTableId);
      setSelectedOrderId(order.id);
      setOrderNotice(`Pedido aberto para a mesa ${order.tableName}.`);
    } catch (createError) {
      setOrderError(
        createError instanceof Error
          ? createError.message
          : 'Não foi possível abrir o pedido.',
      );
    } finally {
      setOrderBusy(false);
    }
  }

  function operationKey(
    type: 'product' | 'dish',
    itemId: string,
    quantity: number,
  ) {
    return `${selectedOrderId}:${type}:${itemId}:${quantity}`;
  }

  async function addItemToOrder(
    item: { productId?: string; menuDishId?: string },
    quantity: number,
  ) {
    if (!selectedOrderId || quantity < 1) return;
    const type = item.productId ? 'product' : 'dish';
    const itemId = item.productId ?? item.menuDishId ?? '';
    const key = operationKey(type, itemId, quantity);
    let operationId = pendingOrderOperations.current.get(key);
    if (!operationId) {
      operationId = createOperationId();
      pendingOrderOperations.current.set(key, operationId);
    }

    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      await addOrderItem(selectedOrderId, { ...item, quantity, operationId });
      pendingOrderOperations.current.delete(key);
      setItemQuantities((prev) => ({ ...prev, [itemId]: 1 }));
      await Promise.all([
        loadTableOrders(selectedTableId),
        item.productId
          ? getSectorProducts(STOCK_SECTOR).then(setBarProducts)
          : Promise.resolve(),
      ]);
      setOrderNotice(
        quantity === 1
          ? '1 unidade adicionada ao pedido.'
          : `${quantity} unidades adicionadas ao pedido.`,
      );
    } catch (addError) {
      setOrderError(
        addError instanceof Error
          ? addError.message
          : 'Não foi possível adicionar o item.',
      );
    } finally {
      setOrderBusy(false);
    }
  }

  function openReductionSheet(item: DiningOrder['items'][number]) {
    setOrderError('');
    setOrderNotice('');
    setReductionTarget(item);
    setReductionQty(1);
    setReductionReason('');
    setReductionError('');
  }

  async function confirmReduceOrderItem() {
    if (!selectedOrderId || !reductionTarget) return;
    if (
      !Number.isInteger(reductionQty) ||
      reductionQty < 1 ||
      reductionQty > reductionTarget.quantityRemaining
    ) {
      setReductionError(
        `Escolha entre 1 e ${reductionTarget.quantityRemaining} unidade(s).`,
      );
      return;
    }

    const trimmedReason = reductionReason.trim();
    if (trimmedReason.length < 3) {
      setReductionError('Informe o motivo da redução (mínimo 3 caracteres).');
      return;
    }

    const key = `${selectedOrderId}:reduce:${reductionTarget.id}:${reductionQty}:${trimmedReason}`;
    let operationId = pendingOrderOperations.current.get(key);
    if (!operationId) {
      operationId = createOperationId();
      pendingOrderOperations.current.set(key, operationId);
    }

    setOrderBusy(true);
    setReductionError('');
    setOrderError('');
    setOrderNotice('');
    try {
      await reduceOrderItem(
        selectedOrderId,
        reductionTarget.id,
        reductionQty,
        operationId,
        trimmedReason,
      );
      pendingOrderOperations.current.delete(key);
      setReductionTarget(null);
      await loadTableOrders(selectedTableId);
      setOrderNotice(
        'Quantidade reduzida; o histórico foi preservado e o estoque não foi reposto.',
      );
    } catch (reduceError) {
      setReductionError(
        reduceError instanceof Error
          ? reduceError.message
          : 'Não foi possível reduzir o item.',
      );
    } finally {
      setOrderBusy(false);
    }
  }

  async function closeCurrentOrder() {
    if (!selectedOrder) return;
    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      await closeDiningOrder(selectedOrder.id);
      setSelectedOrderId('');
      await loadTableOrders(selectedTableId);
      setOrderNotice('Conta fechada e enviada para validação do Admin.');
    } catch (closeError) {
      setOrderError(
        closeError instanceof Error
          ? closeError.message
          : 'Não foi possível fechar a conta.',
      );
    } finally {
      setOrderBusy(false);
    }
  }

  function confirmDeactivateSelectedTable() {
    if (!selectedTable) return;
    Alert.alert(
      'Inativar mesa?',
      `Inativar "${selectedTable.name}"? Mesas com pedido aberto não podem ser inativadas.`,
      [
        { text: 'Cancelar', style: 'cancel' },
        {
          text: 'Inativar mesa',
          style: 'destructive',
          onPress: () => {
            void (async () => {
              setOrderBusy(true);
              setOrderError('');
              setOrderNotice('');
              try {
                await deactivateTable(selectedTable.id);
                setOrderNotice(`${formatTableLabel(selectedTable.name)} inativada.`);
                await loadOrderTables();
              } catch (err) {
                setOrderError(
                  err instanceof Error
                    ? err.message
                    : 'Não foi possível inativar a mesa.',
                );
              } finally {
                setOrderBusy(false);
              }
            })();
          },
        },
      ],
    );
  }

  function refresh() {
    setOrderError('');
    setTablesLoading(true);
    void (async () => {
      await loadOrderTables();
      if (selectedTableId) await loadTableOrders(selectedTableId);
    })();
  }

  function selectTable(tableId: string) {
    setSelectedTableId(tableId);
    setSelectedOrderId('');
  }

  return (
    <View style={styles.screen}>
      <ScreenScroll
        refreshing={refreshing}
        onRefresh={() => {
          setRefreshing(true);
          setOrderError('');
          void (async () => {
            await loadOrderTables();
            if (selectedTableId) await loadTableOrders(selectedTableId);
          })().finally(() => setRefreshing(false));
        }}
      >
        <ScreenHeader
          eyebrow="Operação"
          title="Salão e pedidos"
          intro="Acompanhe mesas livres e ocupadas, lance itens na comanda e feche a conta para validação."
          topRight={
            <IconButton
              icon="refresh"
              accessibilityLabel="Atualizar salão e pedidos"
              onPress={refresh}
              disabled={tablesLoading || orderBusy}
            />
          }
        />

        {staleCacheAt ? (
          <Banner kind="warning">
            Catálogo carregado do cache local (salvo em{' '}
            {formatDateTimeSaoPaulo(staleCacheAt)}) — dados possivelmente
            desatualizados. Lançamentos exigem conexão.
          </Banner>
        ) : null}
        {orderError ? <Banner kind="error">{orderError}</Banner> : null}
        {orderNotice ? <Banner kind="success">{orderNotice}</Banner> : null}

        <Panel
          kicker="Mapa do salão"
          title="Mesas"
          action={
            <View style={styles.panelHeaderRight}>
              <Badge>{tables.length}</Badge>
              {isAdmin ? (
                <Button
                  label="+ Mesa"
                  variant="secondary"
                  onPress={() => {
                    setNewTableName('');
                    setTableSheetOpen(true);
                  }}
                  disabled={orderBusy}
                />
              ) : null}
            </View>
          }
        >
          {tablesLoading ? (
            <LoadingState label="Carregando salão…" />
          ) : tables.length === 0 ? (
            <EmptyState
              title="Nenhuma mesa cadastrada"
              description={
                isAdmin
                  ? 'Toque em "+ Mesa" acima para cadastrar a primeira mesa.'
                  : 'Solicite ao Admin que cadastre uma mesa.'
              }
            />
          ) : (
            <>
              <View style={styles.salonSummary}>
                <Text style={styles.salonSummaryText}>
                  {salonSummary.occupiedCount} ocupada(s) ·{' '}
                  {salonSummary.freeCount} livre(s)
                </Text>
                <Text style={styles.salonSummaryAmount}>
                  {formatBRL(salonSummary.openTotal)}
                </Text>
              </View>

              <View style={styles.chipRow}>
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
                ).map((filterItem) => {
                  const active = salonFilter === filterItem.value;
                  return (
                    <Pressable
                      key={filterItem.value}
                      onPress={() => setSalonFilter(filterItem.value)}
                      accessibilityRole="button"
                      accessibilityState={{ selected: active }}
                      style={[styles.chip, active && styles.chipActive]}
                    >
                      <Text
                        style={[
                          styles.chipText,
                          active && styles.chipTextActive,
                        ]}
                      >
                        {filterItem.label}
                      </Text>
                    </Pressable>
                  );
                })}
              </View>

              {visibleTables.length === 0 ? (
                <EmptyState
                  title="Nenhuma mesa neste filtro"
                  description="Altere o filtro acima para ver o restante do salão."
                />
              ) : (
                <View style={styles.salonGrid}>
                  {visibleTables.map((table) => {
                    const selected = selectedTableId === table.id;
                    const tableOrders = ordersByTable[table.id] ?? [];
                    const occupied = tableOrders.length > 0;
                    const tableTotal = tableOrders.reduce(
                      (sum, item) => sum + item.total,
                      0,
                    );
                    const oldestCreatedAt = tableOrders.reduce<string | null>(
                      (oldest, item) =>
                        !oldest || item.createdAtUtc < oldest
                          ? item.createdAtUtc
                          : oldest,
                      null,
                    );
                    const itemCount = tableOrders.reduce(
                      (sum, order) =>
                        sum +
                        order.items.reduce(
                          (acc, it) => acc + it.quantityRemaining,
                          0,
                        ),
                      0,
                    );

                    return (
                      <Pressable
                        key={table.id}
                        onPress={() => selectTable(table.id)}
                        accessibilityRole="button"
                        accessibilityState={{ selected }}
                        accessibilityLabel={`${formatTableLabel(table.name)}, ${
                          occupied
                            ? `ocupada, total ${formatBRL(tableTotal)}`
                            : 'livre'
                        }`}
                        style={({ pressed }) => [
                          styles.salonCard,
                          occupied && styles.salonCardOccupied,
                          selected && styles.salonCardSelected,
                          pressed && styles.chipPressed,
                        ]}
                      >
                        <View style={styles.salonCardHead}>
                          <Text
                            style={styles.salonCardName}
                            numberOfLines={2}
                          >
                            {table.name}
                          </Text>
                          <View
                            style={[
                              styles.salonDot,
                              occupied && styles.salonDotOccupied,
                            ]}
                          />
                        </View>

                        <Badge tone={occupied ? 'copper' : 'neutral'}>
                          {occupied ? 'Ocupada' : 'Livre'}
                        </Badge>

                        <View style={styles.salonCardFoot}>
                          {occupied ? (
                            <>
                              <Text style={styles.salonCardTotal}>
                                {formatBRL(tableTotal)}
                              </Text>
                              <Text style={styles.salonCardMeta}>
                                {formatElapsedSince(oldestCreatedAt)} ·{' '}
                                {itemCount} un.
                              </Text>
                            </>
                          ) : (
                            <Text style={styles.salonCardFreeLabel}>
                              Disponível
                            </Text>
                          )}
                        </View>
                      </Pressable>
                    );
                  })}
                </View>
              )}
            </>
          )}
        </Panel>

        {selectedTableId ? (
          <>
            <Panel
              kicker={formatTableLabel(selectedTable?.name)}
              title="Pedidos abertos"
              action={
                <View style={styles.panelHeaderRight}>
                  {isAdmin && orders.length === 0 && !ordersLoading ? (
                    <Button
                      label="Inativar mesa"
                      variant="ghost"
                      onPress={confirmDeactivateSelectedTable}
                      disabled={orderBusy}
                    />
                  ) : null}
                  <Button
                    label="Abrir pedido"
                    variant="primary"
                    onPress={() => void startDiningOrder()}
                    disabled={orderBusy}
                  />
                </View>
              }
            >
              {ordersLoading ? (
                <LoadingState label="Carregando pedidos…" />
              ) : orders.length === 0 ? (
                <EmptyState
                  title={`${formatTableLabel(selectedTable?.name)} está livre`}
                  description="Toque em “Abrir pedido” para iniciar o atendimento desta mesa."
                />
              ) : (
                orders.map((order, index) => {
                  const selected = selectedOrderId === order.id;
                  return (
                    <Pressable
                      key={order.id}
                      onPress={() => setSelectedOrderId(order.id)}
                      accessibilityRole="button"
                      accessibilityState={{ selected }}
                      style={[
                        styles.orderOption,
                        index === 0 && styles.orderOptionFirst,
                        selected && styles.orderOptionActive,
                      ]}
                    >
                      <View style={styles.orderOptionMain}>
                        <Text style={styles.orderOptionTitle}>
                          Comanda #{index + 1}
                        </Text>
                        <Text style={styles.rowMeta}>
                          {order.items.length} item(ns) · aberta às{' '}
                          {formatTimeSaoPaulo(order.createdAtUtc)} (há{' '}
                          {formatElapsedSince(order.createdAtUtc)})
                        </Text>
                      </View>
                      <Text style={styles.orderOptionTotal}>
                        {formatBRL(order.total)}
                      </Text>
                    </Pressable>
                  );
                })
              )}
            </Panel>

            {selectedOrder ? (
              <>
                <Panel
                  kicker={selectedOrder.tableName}
                  title="Itens do pedido"
                  action={<Badge tone="copper">{selectedOrder.status}</Badge>}
                  footer={
                    <View style={styles.orderFooter}>
                      <View style={styles.orderTotalBlock}>
                        <Text style={styles.orderTotalLabel}>Total atual</Text>
                        <Text style={styles.orderTotal}>
                          {formatBRL(selectedOrder.total)}
                        </Text>
                      </View>
                      <Button
                        label="Fechar e enviar"
                        variant="primary"
                        onPress={() => void closeCurrentOrder()}
                        disabled={orderBusy || selectedOrder.total <= 0}
                      />
                    </View>
                  }
                >
                  {selectedOrder.items.length === 0 ? (
                    <EmptyState
                      title="Pedido vazio"
                      description="Adicione produtos do Bar ou pratos do cardápio."
                    />
                  ) : (
                    selectedOrder.items.map((item, index) => (
                      <Row
                        key={item.id}
                        first={index === 0}
                        title={<Text style={styles.itemName}>{item.name}</Text>}
                        meta={
                          <Text style={styles.rowMeta}>
                            {item.quantityRemaining} × {formatBRL(item.unitPrice)} ={' '}
                            {formatBRL(item.subtotal)}
                          </Text>
                        }
                        actions={
                          item.quantityRemaining > 0 ? (
                            <Button
                              label="Ajustar qtd."
                              variant="secondary"
                              onPress={() => openReductionSheet(item)}
                              disabled={orderBusy}
                              accessibilityLabel={`Ajustar quantidade de ${item.name}`}
                            />
                          ) : null
                        }
                      >
                        {item.adjustments.length > 0 ? (
                          <View style={styles.adjustments}>
                            {item.adjustments.map((adjustment) => (
                              <Text style={styles.adjustmentText} key={adjustment.id}>
                                Correção {adjustment.quantityDelta} · {adjustment.reason}
                              </Text>
                            ))}
                          </View>
                        ) : null}
                      </Row>
                    ))
                  )}
                </Panel>

                <Panel
                  kicker="Bar"
                  title="Produtos com baixa imediata"
                  action={<Badge>{barProducts.length}</Badge>}
                >
                  {barProducts.length > 0 ? (
                    <ProductFilterControls
                      query={barQuery}
                      onQueryChange={setBarQuery}
                      placeholder="Buscar no Bar (ex.: coca, água)…"
                      showCategories
                      category={barCategory}
                      onCategoryChange={setBarCategory}
                      totalCount={barProducts.length}
                      filteredCount={filteredBarProducts.length}
                    />
                  ) : null}

                  {barProducts.length === 0 ? (
                    <EmptyState title="Nenhum produto ativo do Bar" />
                  ) : filteredBarProducts.length === 0 ? (
                    <EmptyState
                      title="Nenhum produto encontrado"
                      description="Ajuste a busca ou a categoria selecionada."
                    />
                  ) : (
                    filteredBarProducts.map((product, index) => {
                      const qty = getSelectedQuantity(product.id, product.quantity);
                      return (
                        <Row
                          key={product.id}
                          first={index === 0}
                          title={
                            <View style={styles.productLead}>
                              <ProductThumb
                                name={product.name}
                                imageUrl={product.imageUrl}
                                type={product.type}
                                sector="Bar"
                                size="sm"
                              />
                              <View style={styles.productLeadCopy}>
                                <Text style={styles.itemName}>{product.name}</Text>
                                <Text style={styles.rowMeta}>
                                  {product.type ? `${product.type} · ` : ''}
                                  Saldo {product.quantity} un.
                                  {product.quantity <= 0
                                    ? ' (esgotado)'
                                    : product.quantity <= LOW_STOCK_THRESHOLD
                                      ? ' (baixo)'
                                      : ''}{' '}
                                  · {formatBRL(product.salePrice)}
                                </Text>
                              </View>
                            </View>
                          }
                          actions={
                            <View style={styles.stepperActions}>
                              <View style={styles.stepper}>
                                <Pressable
                                  onPress={() =>
                                    updateSelectedQuantity(
                                      product.id,
                                      qty - 1,
                                      product.quantity,
                                    )
                                  }
                                  disabled={
                                    orderBusy || product.quantity < 1 || qty <= 1
                                  }
                                  accessibilityRole="button"
                                  accessibilityLabel={`Diminuir quantidade de ${product.name}`}
                                  style={[
                                    styles.stepperBtn,
                                    (orderBusy ||
                                      product.quantity < 1 ||
                                      qty <= 1) &&
                                      styles.stepperBtnDisabled,
                                  ]}
                                >
                                  <Text style={styles.stepperBtnText}>−</Text>
                                </Pressable>
                                <Text style={styles.stepperValue}>{qty}</Text>
                                <Pressable
                                  onPress={() =>
                                    updateSelectedQuantity(
                                      product.id,
                                      qty + 1,
                                      product.quantity,
                                    )
                                  }
                                  disabled={
                                    orderBusy ||
                                    product.quantity < 1 ||
                                    qty >= product.quantity
                                  }
                                  accessibilityRole="button"
                                  accessibilityLabel={`Aumentar quantidade de ${product.name}`}
                                  style={[
                                    styles.stepperBtn,
                                    (orderBusy ||
                                      product.quantity < 1 ||
                                      qty >= product.quantity) &&
                                      styles.stepperBtnDisabled,
                                  ]}
                                >
                                  <Text style={styles.stepperBtnText}>+</Text>
                                </Pressable>
                              </View>
                              <Button
                                label={`Adicionar ${qty}`}
                                onPress={() =>
                                  void addItemToOrder(
                                    { productId: product.id },
                                    qty,
                                  )
                                }
                                disabled={orderBusy || product.quantity < 1}
                              />
                            </View>
                          }
                        />
                      );
                    })
                  )}
                </Panel>

                <Panel
                  kicker="Cozinha"
                  title="Pratos do catálogo"
                  action={
                    <View style={styles.panelHeaderRight}>
                      <Badge>{menuDishes.length}</Badge>
                      {isAdmin ? (
                        <Button
                          label="+ Prato"
                          variant="secondary"
                          onPress={() => {
                            setEditingDishId(null);
                            setNewDishName('');
                            setNewDishPrice('');
                            setDishSheetOpen(true);
                          }}
                          disabled={orderBusy}
                        />
                      ) : null}
                    </View>
                  }
                  footer={
                    <Text style={styles.panelFootText}>
                      Pratos não baixam estoque da Cozinha ao serem lançados.
                    </Text>
                  }
                >
                  {menuDishes.length > 0 ? (
                    <ProductFilterControls
                      query={dishQuery}
                      onQueryChange={setDishQuery}
                      placeholder="Buscar prato por nome…"
                      totalCount={menuDishes.length}
                      filteredCount={filteredMenuDishes.length}
                    />
                  ) : null}

                  {menuDishes.length === 0 ? (
                    <EmptyState
                      title="Nenhum prato no catálogo"
                      description={
                        isAdmin
                          ? 'Cadastre um prato na administração acima.'
                          : 'Solicite ao Admin o cadastro dos pratos.'
                      }
                    />
                  ) : filteredMenuDishes.length === 0 ? (
                    <EmptyState
                      title="Nenhum prato encontrado"
                      description="Nenhum prato corresponde à busca digitada."
                    />
                  ) : (
                    filteredMenuDishes.map((dish, index) => {
                      const qty = getSelectedQuantity(dish.id, 99);
                      return (
                        <Row
                          key={dish.id}
                          first={index === 0}
                          title={<Text style={styles.itemName}>{dish.name}</Text>}
                          meta={
                            <Text style={styles.rowMeta}>
                              {formatBRL(dish.salePrice)}
                            </Text>
                          }
                          actions={
                            <View style={styles.stepperActions}>
                              {isAdmin ? (
                                <Button
                                  label="Editar"
                                  variant="ghost"
                                  onPress={() => {
                                    setEditingDishId(dish.id);
                                    setNewDishName(dish.name);
                                    setNewDishPrice(String(dish.salePrice));
                                    setDishSheetOpen(true);
                                  }}
                                  disabled={orderBusy}
                                />
                              ) : null}
                              <View style={styles.stepper}>
                                <Pressable
                                  onPress={() =>
                                    updateSelectedQuantity(dish.id, qty - 1, 99)
                                  }
                                  disabled={orderBusy || qty <= 1}
                                  accessibilityRole="button"
                                  accessibilityLabel={`Diminuir quantidade de ${dish.name}`}
                                  style={[
                                    styles.stepperBtn,
                                    (orderBusy || qty <= 1) &&
                                      styles.stepperBtnDisabled,
                                  ]}
                                >
                                  <Text style={styles.stepperBtnText}>−</Text>
                                </Pressable>
                                <Text style={styles.stepperValue}>{qty}</Text>
                                <Pressable
                                  onPress={() =>
                                    updateSelectedQuantity(dish.id, qty + 1, 99)
                                  }
                                  disabled={orderBusy || qty >= 99}
                                  accessibilityRole="button"
                                  accessibilityLabel={`Aumentar quantidade de ${dish.name}`}
                                  style={[
                                    styles.stepperBtn,
                                    (orderBusy || qty >= 99) &&
                                      styles.stepperBtnDisabled,
                                  ]}
                                >
                                  <Text style={styles.stepperBtnText}>+</Text>
                                </Pressable>
                              </View>
                              <Button
                                label={`Adicionar ${qty}`}
                                onPress={() =>
                                  void addItemToOrder(
                                    { menuDishId: dish.id },
                                    qty,
                                  )
                                }
                                disabled={orderBusy}
                              />
                            </View>
                          }
                        />
                      );
                    })
                  )}
                </Panel>
              </>
            ) : null}
          </>
        ) : null}
      </ScreenScroll>

      <Sheet
        visible={reductionTarget !== null}
        title="Reduzir item do pedido"
        description={
          reductionTarget
            ? `${reductionTarget.name} · restante atual: ${reductionTarget.quantityRemaining} un. A redução fica registrada no histórico e não repõe estoque automaticamente.`
            : undefined
        }
        onClose={() => setReductionTarget(null)}
        busy={orderBusy}
        footer={
          <View style={styles.sheetFooter}>
            <Button
              label="Cancelar"
              variant="ghost"
              onPress={() => setReductionTarget(null)}
              disabled={orderBusy}
            />
            <Button
              label="Confirmar redução"
              variant="danger"
              onPress={() => void confirmReduceOrderItem()}
              busy={orderBusy}
              disabled={!reductionReason.trim()}
            />
          </View>
        }
      >
        {reductionTarget ? (
          <View style={styles.sheetBody}>
            <FieldLabel>Quantidade a reduzir</FieldLabel>
            <View style={styles.stepper}>
              <Pressable
                onPress={() =>
                  setReductionQty((prev) => Math.max(1, prev - 1))
                }
                disabled={orderBusy || reductionQty <= 1}
                accessibilityRole="button"
                accessibilityLabel="Diminuir quantidade a reduzir"
                style={[
                  styles.stepperBtn,
                  (orderBusy || reductionQty <= 1) && styles.stepperBtnDisabled,
                ]}
              >
                <Text style={styles.stepperBtnText}>−</Text>
              </Pressable>
              <Text style={styles.stepperValue}>{reductionQty}</Text>
              <Pressable
                onPress={() =>
                  setReductionQty((prev) =>
                    Math.min(reductionTarget.quantityRemaining, prev + 1),
                  )
                }
                disabled={
                  orderBusy || reductionQty >= reductionTarget.quantityRemaining
                }
                accessibilityRole="button"
                accessibilityLabel="Aumentar quantidade a reduzir"
                style={[
                  styles.stepperBtn,
                  (orderBusy ||
                    reductionQty >= reductionTarget.quantityRemaining) &&
                    styles.stepperBtnDisabled,
                ]}
              >
                <Text style={styles.stepperBtnText}>+</Text>
              </Pressable>
            </View>

            <FieldLabel>Sugestões rápidas</FieldLabel>
            <View style={styles.chipRow}>
              {QUICK_REDUCE_REASONS.map((preset) => {
                const selected = reductionReason === preset;
                return (
                  <Pressable
                    key={preset}
                    onPress={() => setReductionReason(preset)}
                    disabled={orderBusy}
                    accessibilityRole="button"
                    accessibilityState={{ selected }}
                    style={[styles.chip, selected && styles.chipActive]}
                  >
                    <Text
                      style={[
                        styles.chipText,
                        selected && styles.chipTextActive,
                      ]}
                    >
                      {preset}
                    </Text>
                  </Pressable>
                );
              })}
            </View>

            <TextField
              label="Motivo da redução"
              value={reductionReason}
              onChangeText={setReductionReason}
              placeholder="Informe ou escolha acima o motivo"
              editable={!orderBusy}
            />

            {reductionError ? (
              <Banner kind="error">{reductionError}</Banner>
            ) : null}
          </View>
        ) : null}
      </Sheet>

      <Sheet
        visible={tableSheetOpen}
        title="Nova mesa"
        description="Cadastre uma mesa ou posição de balcão para o salão."
        onClose={() => setTableSheetOpen(false)}
        busy={orderBusy}
        footer={
          <>
            <Button
              label="Cancelar"
              variant="ghost"
              onPress={() => setTableSheetOpen(false)}
              disabled={orderBusy}
            />
            <Button
              label="Criar mesa"
              variant="primary"
              onPress={() => void addRestaurantTable()}
              busy={orderBusy}
              disabled={!newTableName.trim()}
            />
          </>
        }
      >
        <TextField
          label="Nome da mesa"
          value={newTableName}
          onChangeText={setNewTableName}
          placeholder="Ex.: Mesa 07 ou Balcão 03"
          autoFocus
          editable={!orderBusy}
          onSubmitEditing={() => void addRestaurantTable()}
        />
      </Sheet>

      <Sheet
        visible={dishSheetOpen}
        title={editingDishId ? 'Editar prato' : 'Novo prato do catálogo'}
        description="Pratos do catálogo podem ser adicionados às comandas e ao cardápio diário."
        onClose={() => setDishSheetOpen(false)}
        busy={orderBusy}
        footer={
          <>
            <Button
              label="Cancelar"
              variant="ghost"
              onPress={() => setDishSheetOpen(false)}
              disabled={orderBusy}
            />
            <Button
              label={editingDishId ? 'Salvar prato' : 'Cadastrar prato'}
              variant="primary"
              onPress={() => void saveDish()}
              busy={orderBusy}
              disabled={!newDishName.trim() || !newDishPrice.trim()}
            />
          </>
        }
      >
        <TextField
          label="Nome do prato"
          value={newDishName}
          onChangeText={setNewDishName}
          placeholder="Ex.: Risoto de cogumelos"
          autoCapitalize="words"
          autoFocus
          editable={!orderBusy}
        />
        <TextField
          label="Preço de venda"
          value={newDishPrice}
          onChangeText={setNewDishPrice}
          keyboardType="numeric"
          placeholder="Ex.: 42,90"
          editable={!orderBusy}
        />
      </Sheet>
    </View>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: colors.canvas,
  },
  formBlock: {
    paddingVertical: space.sm,
  },
  sectionDivider: {
    height: 1,
    marginVertical: space.md,
    backgroundColor: colors.lineSoft,
  },
  inlineActions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
  },
  panelHeaderRight: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: space.sm,
  },
  salonSummary: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    flexWrap: 'wrap',
    gap: space.sm,
    marginTop: space.sm,
    paddingHorizontal: space.md,
    paddingVertical: space.sm,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceMuted,
  },
  salonSummaryText: {
    color: colors.muted,
    fontSize: 12,
    fontWeight: '600',
  },
  salonSummaryAmount: {
    color: colors.ink,
    fontFamily: monoFont,
    fontSize: 13,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  salonGrid: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    justifyContent: 'space-between',
    rowGap: space.sm,
    paddingVertical: space.sm,
  },
  salonCard: {
    width: '48.5%',
    minHeight: 108,
    justifyContent: 'space-between',
    gap: space.sm,
    padding: space.md,
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.md,
    backgroundColor: colors.surfaceRaised,
  },
  salonCardOccupied: {
    borderColor: colors.copper,
    backgroundColor: '#FBF5EE',
  },
  salonCardSelected: {
    borderWidth: 2,
    borderColor: colors.copperStrong,
  },
  salonCardHead: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    justifyContent: 'space-between',
    gap: space.xs,
  },
  salonCardName: {
    flex: 1,
    color: colors.ink,
    fontSize: 15,
    fontWeight: '700',
  },
  salonDot: {
    width: 8,
    height: 8,
    marginTop: 5,
    borderRadius: 4,
    backgroundColor: colors.line,
  },
  salonDotOccupied: {
    backgroundColor: colors.copper,
  },
  salonCardFoot: {
    gap: 2,
  },
  salonCardTotal: {
    color: colors.copperStrong,
    fontFamily: monoFont,
    fontSize: 15,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  salonCardMeta: {
    color: colors.muted,
    fontFamily: monoFont,
    fontSize: 11,
    fontVariant: ['tabular-nums'],
  },
  salonCardFreeLabel: {
    color: colors.muted,
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
  },
  chipRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
    paddingVertical: space.sm,
  },
  chip: {
    minHeight: sizes.control,
    justifyContent: 'center',
    paddingHorizontal: space.md,
    borderRadius: radius.sm,
    borderWidth: 1,
    borderColor: colors.line,
    backgroundColor: colors.surfaceRaised,
  },
  chipActive: {
    borderColor: colors.copper,
    backgroundColor: colors.copperSurface,
  },
  chipPressed: {
    opacity: 0.75,
  },
  chipText: {
    color: colors.inkSoft,
    fontSize: 13,
    fontWeight: '600',
  },
  chipTextActive: {
    color: colors.copperStrong,
  },
  orderOption: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: space.md,
    paddingVertical: space.md,
    paddingHorizontal: space.md,
    marginBottom: space.sm,
    borderWidth: 1,
    borderColor: colors.lineSoft,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceRaised,
  },
  orderOptionFirst: {
    marginTop: space.sm,
  },
  orderOptionActive: {
    borderColor: colors.copper,
    backgroundColor: colors.copperSurface,
  },
  orderOptionMain: {
    flex: 1,
    gap: 2,
  },
  orderOptionTitle: {
    color: colors.ink,
    fontSize: 14,
    fontWeight: '700',
  },
  orderOptionTotal: {
    color: colors.copperStrong,
    fontSize: 14,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  productLead: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.sm,
  },
  productLeadCopy: {
    flex: 1,
    gap: 2,
  },
  itemName: {
    color: colors.ink,
    fontSize: 15,
    fontWeight: '700',
  },
  rowMeta: {
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
  adjustments: {
    gap: 2,
    marginTop: 4,
  },
  adjustmentText: {
    color: colors.danger,
    fontSize: 11,
    lineHeight: 16,
  },
  orderFooter: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    flexWrap: 'wrap',
    gap: space.md,
  },
  orderTotalBlock: {
    gap: 2,
  },
  orderTotalLabel: {
    color: colors.muted,
    fontSize: 10,
    fontWeight: '700',
    letterSpacing: 1,
    textTransform: 'uppercase',
  },
  orderTotal: {
    color: colors.ink,
    fontSize: 20,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  panelFootText: {
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
  stepperActions: {
    flexDirection: 'row',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: space.sm,
  },
  stepper: {
    flexDirection: 'row',
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceRaised,
  },
  stepperBtn: {
    minWidth: 40,
    minHeight: 40,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: space.sm,
  },
  stepperBtnDisabled: {
    opacity: 0.35,
  },
  stepperBtnText: {
    color: colors.ink,
    fontSize: 18,
    fontWeight: '700',
  },
  stepperValue: {
    minWidth: 28,
    textAlign: 'center',
    color: colors.ink,
    fontFamily: monoFont,
    fontSize: 14,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  sheetBody: {
    gap: space.sm,
  },
  sheetFooter: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
    gap: space.sm,
  },
});
