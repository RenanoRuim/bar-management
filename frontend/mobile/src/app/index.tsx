import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  KeyboardAvoidingView,
  Modal,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import {
  ApiError,
  addOrderItem,
  clearAccessToken,
  closeDiningOrder,
  changeProductStock,
  compensateStock,
  createDiningOrder,
  createMenuDish,
  createOperationId,
  createTable,
  createSectorProduct,
  deactivateSectorProduct,
  getCurrentUser,
  getActiveOrders,
  getMenuDishes,
  getPendingReviews,
  getRejectedReviews,
  getSectorProducts,
  getTables,
  login,
  productTypes,
  readAccessToken,
  reviewInternalConsumption,
  storeAccessToken,
  stockExitReasons,
  updateSectorProduct,
  updateMenuDish,
  type AuthenticatedUser,
  type DiningOrder,
  type InternalConsumptionReview,
  type MenuDish,
  type Product,
  type ProductDetails,
  type ProductType,
  type StockExitReason,
  type StockSector,
  type RestaurantTable,
  reduceOrderItem,
} from '@/api/products';

type Dialog =
  | { kind: 'create' }
  | { kind: 'edit'; product: Product }
  | { kind: 'stock'; product: Product; movement: 'entries' | 'withdrawals' }
  | { kind: 'review'; review: InternalConsumptionReview; approved: boolean }
  | { kind: 'adjustment'; review: InternalConsumptionReview };

type ProductForm = {
  name: string;
  quantity: string;
  salePrice: string;
  type: ProductType;
};

function emptyForm(sector: StockSector): ProductForm {
  return { name: '', quantity: '0', salePrice: sector === 'Bar' ? '' : '', type: 'Bebidas' };
}

export default function HomeScreen() {
  const [view, setView] = useState<'stock' | 'orders'>('stock');
  const [products, setProducts] = useState<Product[]>([]);
  const [reviews, setReviews] = useState<InternalConsumptionReview[]>([]);
  const [rejectedReviews, setRejectedReviews] = useState<InternalConsumptionReview[]>([]);
  const [sector, setSector] = useState<StockSector>('Bar');
  const [user, setUser] = useState<AuthenticatedUser | null>(null);
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const [form, setForm] = useState<ProductForm>(emptyForm('Bar'));
  const [stockQuantity, setStockQuantity] = useState('');
  const [stockReason, setStockReason] = useState<StockExitReason>('Perda');
  const [reviewReason, setReviewReason] = useState('');
  const [adjustmentDelta, setAdjustmentDelta] = useState('');
  const [adjustmentJustification, setAdjustmentJustification] = useState('');
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [authLoading, setAuthLoading] = useState(true);
  const [authBusy, setAuthBusy] = useState(false);
  const [authEmail, setAuthEmail] = useState('');
  const [authPassword, setAuthPassword] = useState('');
  const [authError, setAuthError] = useState('');
  const [tables, setTables] = useState<RestaurantTable[]>([]);
  const [selectedTableId, setSelectedTableId] = useState('');
  const [orders, setOrders] = useState<DiningOrder[]>([]);
  const [selectedOrderId, setSelectedOrderId] = useState('');
  const [barProducts, setBarProducts] = useState<Product[]>([]);
  const [menuDishes, setMenuDishes] = useState<MenuDish[]>([]);
  const [newTableName, setNewTableName] = useState('');
  const [newDishName, setNewDishName] = useState('');
  const [newDishPrice, setNewDishPrice] = useState('');
  const [editingDishId, setEditingDishId] = useState<string | null>(null);
  const [ordersLoading, setOrdersLoading] = useState(false);
  const [orderBusy, setOrderBusy] = useState(false);
  const [orderError, setOrderError] = useState('');
  const [orderNotice, setOrderNotice] = useState('');
  const pendingOrderOperations = useRef(new Map<string, string>());

  const isAdmin = user?.roles.includes('Admin') ?? false;
  const selectedOrder = orders.find((order) => order.id === selectedOrderId) ?? null;

  const loadOrderTables = useCallback(async (): Promise<RestaurantTable[]> => {
    try {
      const [tableList, dishes, barInventory] = await Promise.all([
        getTables(),
        getMenuDishes(),
        getSectorProducts('Bar'),
      ]);
      setTables(tableList);
      setMenuDishes(dishes);
      setBarProducts(barInventory);
      setSelectedTableId((current) =>
        tableList.some((table) => table.id === current) ? current : tableList[0]?.id ?? '',
      );
      return tableList;
    } catch (loadError) {
      setOrderError(loadError instanceof Error ? loadError.message : 'Não foi possível carregar as mesas.');
      return [];
    }
  }, []);

  const loadTableOrders = useCallback(async (tableId: string) => {
    if (!tableId) {
      setOrders([]);
      setSelectedOrderId('');
      return;
    }
    setOrdersLoading(true);
    try {
      const activeOrders = await getActiveOrders(tableId);
      setOrders(activeOrders);
      setSelectedOrderId((current) =>
        activeOrders.some((order) => order.id === current) ? current : activeOrders[0]?.id ?? '',
      );
    } catch (loadError) {
      setOrderError(loadError instanceof Error ? loadError.message : 'Não foi possível carregar os pedidos.');
    } finally {
      setOrdersLoading(false);
    }
  }, []);

  const loadProducts = useCallback(async () => {
    try {
      setProducts(await getSectorProducts(sector));
      if (user?.roles.includes('Admin')) {
        const [pending, rejected] = await Promise.all([
          getPendingReviews(sector),
          getRejectedReviews(sector),
        ]);
        setReviews(pending);
        setRejectedReviews(rejected);
      } else {
        setReviews([]);
        setRejectedReviews([]);
      }
    } catch (loadError) {
      if (loadError instanceof ApiError && loadError.status === 401) {
        await clearAccessToken();
        setUser(null);
        setAuthError('Sua sessão expirou. Entre novamente.');
        return;
      }
      setError(loadError instanceof Error ? loadError.message : 'Não foi possível carregar os produtos.');
    } finally {
      setLoading(false);
    }
  }, [sector, user]);

  useEffect(() => {
    let cancelled = false;
    void (async () => {
      try {
        const token = await readAccessToken();
        if (token) {
          await storeAccessToken(token);
          const currentUser = await getCurrentUser();
          if (!cancelled) setUser(currentUser);
        }
      } catch (loadError) {
        if (loadError instanceof ApiError && loadError.status === 401) {
          await clearAccessToken();
        }
        if (!cancelled) {
          setAuthError(loadError instanceof Error ? loadError.message : 'Não foi possível restaurar a sessão.');
        }
      } finally {
        if (!cancelled) setAuthLoading(false);
      }
    })();

    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (!user) {
      return;
    }

    const currentUser = user;
    let cancelled = false;
    async function refreshSector() {
      try {
        const items = await getSectorProducts(sector);
        const [pending, rejected] = currentUser.roles.includes('Admin')
          ? await Promise.all([getPendingReviews(sector), getRejectedReviews(sector)])
          : [[], []];
        if (!cancelled) {
          setProducts(items);
          setReviews(pending);
          setRejectedReviews(rejected);
        }
      } catch (loadError) {
        if (cancelled) return;
        if (loadError instanceof ApiError && loadError.status === 401) {
          await clearAccessToken();
          setUser(null);
          setAuthError('Sua sessão expirou. Entre novamente.');
        } else {
          setError(loadError instanceof Error ? loadError.message : 'Não foi possível carregar o estoque.');
        }
      } finally {
        if (!cancelled) setLoading(false);
      }
    }

    void refreshSector();
    return () => {
      cancelled = true;
    };
  }, [user, sector]);

  async function submitLogin() {
    setAuthBusy(true);
    setAuthError('');
    try {
      const result = await login(authEmail.trim(), authPassword);
      await storeAccessToken(result.accessToken);
      setLoading(true);
      setUser(result.user);
      setAuthPassword('');
    } catch (loginError) {
      await clearAccessToken();
      setAuthError(loginError instanceof Error ? loginError.message : 'Não foi possível entrar.');
    } finally {
      setAuthBusy(false);
    }
  }

  async function signOut() {
    await clearAccessToken();
    setUser(null);
    setProducts([]);
    setTables([]);
    setOrders([]);
    setSelectedOrderId('');
    setLoading(false);
    setAuthPassword('');
    setAuthError('');
  }

  function openCreate() {
    setForm(emptyForm(sector));
    setDialog({ kind: 'create' });
    setError('');
  }

  function openEdit(product: Product) {
    setForm({
      name: product.name,
      quantity: String(product.quantity),
      salePrice: product.salePrice === null ? '' : String(product.salePrice),
      type: product.type ?? 'Bebidas',
    });
    setDialog({ kind: 'edit', product });
    setError('');
  }

  function openStock(product: Product, movement: 'entries' | 'withdrawals') {
    setStockQuantity('');
    setStockReason('Perda');
    setDialog({ kind: 'stock', product, movement });
    setError('');
  }

  function openReview(review: InternalConsumptionReview, approved: boolean) {
    setReviewReason(approved ? 'Consumo conferido' : '');
    setDialog({ kind: 'review', review, approved });
    setError('');
  }

  function openAdjustment(review: InternalConsumptionReview) {
    setAdjustmentDelta('');
    setAdjustmentJustification('');
    setDialog({ kind: 'adjustment', review });
    setError('');
  }

  async function submitDialog() {
    if (!dialog) return;

    setBusy(true);
    setError('');
    setNotice('');
    try {
      if (dialog.kind === 'create') {
        const details: ProductDetails = {
          name: form.name.trim(),
          salePrice: sector === 'Bar' ? Number(form.salePrice.replace(',', '.')) : null,
          type: sector === 'Bar' ? form.type : null,
        };
        await createSectorProduct(sector, {
          ...details,
          quantity: Number(form.quantity),
        });
        setNotice('Produto cadastrado.');
      } else if (dialog.kind === 'edit') {
        await updateSectorProduct(sector, dialog.product.id, {
          name: form.name.trim(),
          salePrice: sector === 'Bar' ? Number(form.salePrice.replace(',', '.')) : null,
          type: sector === 'Bar' ? form.type : null,
        });
        setNotice('Produto atualizado.');
      } else if (dialog.kind === 'stock') {
        await changeProductStock(
          sector,
          dialog.product.id,
          dialog.movement,
          Number(stockQuantity),
          dialog.movement === 'withdrawals' ? stockReason : undefined,
        );
        setNotice(dialog.movement === 'entries' ? 'Entrada registrada.' : 'Retirada registrada.');
      } else if (dialog.kind === 'review') {
        await reviewInternalConsumption(
          sector,
          dialog.review.id,
          dialog.approved,
          reviewReason.trim(),
        );
        setNotice(dialog.approved
          ? 'Consumo interno aprovado.'
          : 'Consumo interno rejeitado; o saldo não foi alterado.');
      } else {
        const delta = Number(adjustmentDelta);
        if (!Number.isInteger(delta) || delta === 0 || delta === -2147483648) {
          throw new Error('Informe um ajuste inteiro diferente de zero.');
        }
        await compensateStock(
          sector,
          dialog.review.productId,
          dialog.review.movementId,
          delta,
          adjustmentJustification.trim(),
        );
        setNotice('Ajuste compensatório registrado no histórico.');
      }

      setDialog(null);
      await loadProducts();
    } catch (saveError) {
      if (saveError instanceof ApiError && saveError.status === 401) {
        await clearAccessToken();
        setUser(null);
        setProducts([]);
        setReviews([]);
        setRejectedReviews([]);
        setAuthError('Sua sessão expirou. Entre novamente.');
        return;
      }
      setError(saveError instanceof Error ? saveError.message : 'Não foi possível salvar a alteração.');
    } finally {
      setBusy(false);
    }
  }

  async function deactivate(product: Product) {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      await deactivateSectorProduct(sector, product.id);
      setNotice('Produto inativado.');
      await loadProducts();
    } catch (deactivateError) {
      if (deactivateError instanceof ApiError && deactivateError.status === 401) {
        await clearAccessToken();
        setUser(null);
        setProducts([]);
        setAuthError('Sua sessão expirou. Entre novamente.');
        return;
      }
      setError(deactivateError instanceof Error ? deactivateError.message : 'Não foi possível inativar o produto.');
    } finally {
      setBusy(false);
    }
  }

  async function addRestaurantTable() {
    const name = newTableName.trim();
    if (!name) return;
    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      const table = await createTable(name);
      setNewTableName('');
      await loadOrderTables();
      setSelectedTableId(table.id);
      await loadTableOrders(table.id);
      setOrderNotice(`Mesa ${table.name} criada.`);
    } catch (createError) {
      setOrderError(createError instanceof Error ? createError.message : 'Não foi possível criar a mesa.');
    } finally {
      setOrderBusy(false);
    }
  }

  async function addMenuDish() {
    const name = newDishName.trim();
    const price = Number(newDishPrice.replace(',', '.'));
    if (!name || !Number.isFinite(price) || price <= 0) {
      setOrderError('Informe nome e preço válido para o prato.');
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
      setNewDishName('');
      setNewDishPrice('');
      setEditingDishId(null);
      await loadOrderTables();
      setOrderNotice(editingDishId ? 'Prato atualizado no catálogo.' : 'Prato cadastrado no catálogo.');
    } catch (createError) {
      setOrderError(createError instanceof Error ? createError.message : 'Não foi possível cadastrar o prato.');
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
      setOrderError(createError instanceof Error ? createError.message : 'Não foi possível abrir o pedido.');
    } finally {
      setOrderBusy(false);
    }
  }

  async function addItemToOrder(item: { productId?: string; menuDishId?: string }) {
    if (!selectedOrderId) return;
    const type = item.productId ? 'product' : 'dish';
    const itemId = item.productId ?? item.menuDishId!;
    const operationKey = `${selectedOrderId}:${type}:${itemId}`;
    let operationId = pendingOrderOperations.current.get(operationKey);
    if (!operationId) {
      operationId = createOperationId();
      pendingOrderOperations.current.set(operationKey, operationId);
    }

    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      await addOrderItem(selectedOrderId, { ...item, quantity: 1, operationId });
      pendingOrderOperations.current.delete(operationKey);
      await loadTableOrders(selectedTableId);
      setOrderNotice('Item adicionado ao pedido.');
    } catch (addError) {
      setOrderError(addError instanceof Error ? addError.message : 'Não foi possível adicionar o item.');
    } finally {
      setOrderBusy(false);
    }
  }

  async function reduceOrderItemByOne(item: DiningOrder['items'][number]) {
    if (!selectedOrderId) return;
    const operationKey = `${selectedOrderId}:reduce:${item.id}`;
    let operationId = pendingOrderOperations.current.get(operationKey);
    if (!operationId) {
      operationId = createOperationId();
      pendingOrderOperations.current.set(operationKey, operationId);
    }

    setOrderBusy(true);
    setOrderError('');
    setOrderNotice('');
    try {
      await reduceOrderItem(
        selectedOrderId,
        item.id,
        1,
        operationId,
        'Correção solicitada durante o atendimento',
      );
      pendingOrderOperations.current.delete(operationKey);
      await loadTableOrders(selectedTableId);
      setOrderNotice('Quantidade reduzida; o histórico foi preservado e o estoque não foi reposto.');
    } catch (reduceError) {
      setOrderError(reduceError instanceof Error ? reduceError.message : 'Não foi possível reduzir o item.');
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
      setOrderError(closeError instanceof Error ? closeError.message : 'Não foi possível fechar a conta.');
    } finally {
      setOrderBusy(false);
    }
  }

  function confirmDeactivate(product: Product) {
    Alert.alert(
      'Inativar produto?',
      `${product.name} deixará de aparecer na lista. O histórico será mantido.`,
      [
        { text: 'Cancelar', style: 'cancel' },
        { text: 'Inativar', style: 'destructive', onPress: () => void deactivate(product) },
      ],
    );
  }

  const isCreating = dialog?.kind === 'create';
  const isEditing = dialog?.kind === 'edit';
  const isStockDialog = dialog?.kind === 'stock';
  if (authLoading) {
    return (
      <View style={[styles.screen, styles.authLoading]}>
        <ActivityIndicator size="large" color="#193d31" />
      </View>
    );
  }

  if (!user) {
    return (
      <KeyboardAvoidingView
        style={[styles.screen, styles.loginScreen]}
        behavior={Platform.OS === 'ios' ? 'padding' : undefined}
      >
        <View style={styles.loginCard}>
          <View style={styles.brandMark}>
            <Text style={styles.brandLetter}>B</Text>
          </View>
          <Text style={styles.eyebrow}>BAR MANAGEMENT V2</Text>
          <Text style={styles.loginTitle}>Entrar</Text>
          <Text style={styles.subtitle}>Use sua conta para acessar o estoque.</Text>

          <Text style={styles.inputLabel}>E-mail</Text>
          <TextInput
            style={styles.input}
            value={authEmail}
            onChangeText={setAuthEmail}
            autoCapitalize="none"
            autoComplete="email"
            keyboardType="email-address"
            textContentType="emailAddress"
            editable={!authBusy}
          />
          <Text style={styles.inputLabel}>Senha</Text>
          <TextInput
            style={styles.input}
            value={authPassword}
            onChangeText={setAuthPassword}
            autoCapitalize="none"
            autoComplete="password"
            secureTextEntry
            textContentType="password"
            editable={!authBusy}
            onSubmitEditing={() => void submitLogin()}
          />
          {authError ? <Text style={styles.errorMessage}>{authError}</Text> : null}
          <Pressable
            style={[styles.button, styles.primaryButton, styles.loginButton]}
            onPress={() => void submitLogin()}
            disabled={authBusy || !authEmail.trim() || !authPassword}
          >
            <Text style={styles.primaryButtonText}>{authBusy ? 'Entrando…' : 'Entrar'}</Text>
          </Pressable>
        </View>
      </KeyboardAvoidingView>
    );
  }

  return (
    <View style={styles.screen}>
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <View style={styles.header}>
          <View style={styles.brandMark}>
            <Text style={styles.brandLetter}>B</Text>
          </View>
          <View style={styles.headerText}>
            <Text style={styles.eyebrow}>BAR MANAGEMENT V2</Text>
            <Text style={styles.title}>
              {view === 'stock' ? `Estoque · ${sector}` : 'Mesas e pedidos'}
            </Text>
            <Text style={styles.subtitle}>{user.email}</Text>
          </View>
          <Pressable style={[styles.button, styles.secondaryButton]} onPress={() => void signOut()}>
            <Text style={styles.secondaryButtonText}>Sair</Text>
          </Pressable>
        </View>

        <View style={styles.productActions}>
          <Pressable
            style={[styles.button, view === 'stock' ? styles.primaryButton : styles.secondaryButton]}
            onPress={() => setView('stock')}
          >
            <Text style={view === 'stock' ? styles.primaryButtonText : styles.secondaryButtonText}>Estoque</Text>
          </Pressable>
          <Pressable
            style={[styles.button, view === 'orders' ? styles.primaryButton : styles.secondaryButton]}
            onPress={() => {
              setView('orders');
              setOrderError('');
              void (async () => {
                const tableList = await loadOrderTables();
                const table = tableList.find((item) => item.id === selectedTableId) ?? tableList[0];
                if (table) {
                  setSelectedTableId(table.id);
                  await loadTableOrders(table.id);
                }
              })();
            }}
          >
            <Text style={view === 'orders' ? styles.primaryButtonText : styles.secondaryButtonText}>Mesas e pedidos</Text>
          </Pressable>
        </View>

        {view === 'orders' ? (
          <View>
            <View style={styles.toolbar}>
              <Text style={styles.sectionTitle}>Mesas e pedidos</Text>
              <Pressable
                style={[styles.button, styles.secondaryButton]}
                onPress={() => {
                  setOrderError('');
                  void (async () => {
                    const tableList = await loadOrderTables();
                    const table = tableList.find((item) => item.id === selectedTableId) ?? tableList[0];
                    if (table) await loadTableOrders(table.id);
                  })();
                }}
                disabled={ordersLoading || orderBusy}
              >
                <Text style={styles.secondaryButtonText}>Atualizar</Text>
              </Pressable>
            </View>
            {orderError ? <Text style={styles.errorMessage}>{orderError}</Text> : null}
            {orderNotice ? <Text style={styles.successMessage}>{orderNotice}</Text> : null}

            {isAdmin && (
              <View style={styles.reviewPanel}>
                <Text style={styles.reviewTitle}>Administração do atendimento</Text>
                <Text style={styles.inputLabel}>Nova mesa</Text>
                <View style={styles.inlineForm}>
                  <TextInput
                    style={[styles.input, styles.inlineInput]}
                    value={newTableName}
                    onChangeText={setNewTableName}
                    placeholder="Ex.: Mesa 1"
                  />
                  <Pressable
                    style={[styles.button, styles.primaryButton]}
                    onPress={() => void addRestaurantTable()}
                    disabled={orderBusy || !newTableName.trim()}
                  >
                    <Text style={styles.primaryButtonText}>Criar mesa</Text>
                  </Pressable>
                </View>
                <Text style={styles.inputLabel}>
                  {editingDishId ? 'Editar prato do catálogo' : 'Novo prato do catálogo'}
                </Text>
                <TextInput
                  style={styles.input}
                  value={newDishName}
                  onChangeText={setNewDishName}
                  placeholder="Nome do prato"
                />
                <View style={styles.inlineForm}>
                  <TextInput
                    style={[styles.input, styles.inlineInput]}
                    value={newDishPrice}
                    onChangeText={setNewDishPrice}
                    keyboardType="decimal-pad"
                    placeholder="Preço"
                  />
                  <Pressable
                    style={[styles.button, styles.primaryButton]}
                    onPress={() => void addMenuDish()}
                    disabled={orderBusy || !newDishName.trim() || !newDishPrice.trim()}
                  >
                    <Text style={styles.primaryButtonText}>
                      {editingDishId ? 'Salvar prato' : 'Cadastrar prato'}
                    </Text>
                  </Pressable>
                  {editingDishId && (
                    <Pressable
                      style={[styles.button, styles.secondaryButton]}
                      onPress={() => {
                        setEditingDishId(null);
                        setNewDishName('');
                        setNewDishPrice('');
                      }}
                    >
                      <Text style={styles.secondaryButtonText}>Cancelar edição</Text>
                    </Pressable>
                  )}
                </View>
              </View>
            )}

            <View style={styles.reviewPanel}>
              <Text style={styles.reviewTitle}>Escolha uma mesa</Text>
              {tables.length === 0 ? (
                <Text style={styles.emptyText}>
                  Nenhuma mesa cadastrada. {isAdmin ? 'Cadastre uma mesa acima.' : 'Solicite ao Admin que cadastre uma mesa.'}
                </Text>
              ) : (
                <View style={styles.productActions}>
                  {tables.map((table) => (
                    <Pressable
                      key={table.id}
                      style={[
                        styles.button,
                        selectedTableId === table.id ? styles.primaryButton : styles.secondaryButton,
                      ]}
                      onPress={() => {
                        setSelectedTableId(table.id);
                        setSelectedOrderId('');
                        void loadTableOrders(table.id);
                      }}
                    >
                      <Text style={selectedTableId === table.id
                        ? styles.primaryButtonText
                        : styles.secondaryButtonText}
                      >
                        {table.name}
                      </Text>
                    </Pressable>
                  ))}
                </View>
              )}
            </View>

            {selectedTableId && (
              <>
                <View style={styles.reviewPanel}>
                  <View style={styles.inlineForm}>
                    <Text style={[styles.reviewTitle, styles.inlineTitle]}>Pedidos abertos</Text>
                    <Pressable
                      style={[styles.button, styles.primaryButton]}
                      onPress={() => void startDiningOrder()}
                      disabled={orderBusy}
                    >
                      <Text style={styles.primaryButtonText}>Abrir pedido</Text>
                    </Pressable>
                  </View>
                  {ordersLoading ? (
                    <ActivityIndicator style={styles.loader} color="#193d31" />
                  ) : orders.length === 0 ? (
                    <Text style={styles.emptyText}>Não há pedidos abertos nesta mesa.</Text>
                  ) : orders.map((order) => (
                    <Pressable
                      key={order.id}
                      style={[
                        styles.orderSelect,
                        selectedOrderId === order.id && styles.orderSelectActive,
                      ]}
                      onPress={() => setSelectedOrderId(order.id)}
                    >
                      <Text style={styles.reviewText}>
                        Pedido {order.id.slice(0, 8)} · {order.items.length} itens · R$ {order.total.toFixed(2)}
                      </Text>
                    </Pressable>
                  ))}
                </View>

                {selectedOrder && (
                  <>
                    <View style={styles.reviewPanel}>
                      <Text style={styles.reviewTitle}>Pedido · {selectedOrder.tableName}</Text>
                      {selectedOrder.items.length === 0 ? (
                        <Text style={styles.emptyText}>Adicione produtos do Bar ou pratos.</Text>
                      ) : selectedOrder.items.map((item) => (
                        <View style={styles.orderItemRow} key={item.id}>
                          <View style={styles.productNameBlock}>
                            <Text style={styles.productName}>{item.name}</Text>
                            <Text style={styles.reviewText}>
                              {item.quantityRemaining} × R$ {item.unitPrice.toFixed(2)} = R$ {item.subtotal.toFixed(2)}
                            </Text>
                            {item.adjustments.map((adjustment) => (
                              <Text style={styles.adjustmentText} key={adjustment.id}>
                                Correção: {adjustment.quantityDelta} · {adjustment.reason}
                              </Text>
                            ))}
                          </View>
                          {item.quantityRemaining > 0 && (
                            <Pressable
                              style={[styles.button, styles.dangerButton]}
                              onPress={() => void reduceOrderItemByOne(item)}
                              disabled={orderBusy}
                            >
                              <Text style={styles.dangerButtonText}>−1</Text>
                            </Pressable>
                          )}
                        </View>
                      ))}
                      <Text style={styles.orderTotal}>Total atual: R$ {selectedOrder.total.toFixed(2)}</Text>
                      <Pressable
                        style={[styles.button, styles.primaryButton]}
                        onPress={() => void closeCurrentOrder()}
                        disabled={orderBusy || selectedOrder.total <= 0}
                      >
                        <Text style={styles.primaryButtonText}>
                          {orderBusy ? 'Processando…' : 'Fechar conta · enviar para validação'}
                        </Text>
                      </Pressable>
                    </View>

                    <View style={styles.reviewPanel}>
                      <Text style={styles.reviewTitle}>Produtos do Bar · baixa ao adicionar</Text>
                      {barProducts.length === 0 ? (
                        <Text style={styles.emptyText}>Nenhum produto ativo do Bar.</Text>
                      ) : barProducts.map((product) => (
                        <View style={styles.orderItemRow} key={product.id}>
                          <Text style={styles.reviewText}>
                            {product.name} · saldo {product.quantity} · R$ {product.salePrice?.toFixed(2)}
                          </Text>
                          <Pressable
                            style={[styles.button, styles.secondaryButton]}
                            onPress={() => void addItemToOrder({ productId: product.id })}
                            disabled={orderBusy || product.quantity < 1}
                          >
                            <Text style={styles.secondaryButtonText}>Adicionar 1</Text>
                          </Pressable>
                        </View>
                      ))}
                    </View>

                    <View style={styles.reviewPanel}>
                      <Text style={styles.reviewTitle}>Pratos · sem baixa automática na Cozinha</Text>
                      {menuDishes.length === 0 ? (
                        <Text style={styles.emptyText}>Nenhum prato cadastrado no catálogo.</Text>
                      ) : menuDishes.map((dish) => (
                        <View style={styles.orderItemRow} key={dish.id}>
                          <View style={styles.productNameBlock}>
                            <Text style={styles.reviewText}>{dish.name} · R$ {dish.salePrice.toFixed(2)}</Text>
                            {isAdmin && (
                              <Pressable
                                style={[styles.button, styles.secondaryButton, styles.dishEditButton]}
                                onPress={() => {
                                  setEditingDishId(dish.id);
                                  setNewDishName(dish.name);
                                  setNewDishPrice(String(dish.salePrice));
                                }}
                                disabled={orderBusy}
                              >
                                <Text style={styles.secondaryButtonText}>Editar preço/prato</Text>
                              </Pressable>
                            )}
                          </View>
                          <Pressable
                            style={[styles.button, styles.secondaryButton]}
                            onPress={() => void addItemToOrder({ menuDishId: dish.id })}
                            disabled={orderBusy}
                          >
                            <Text style={styles.secondaryButtonText}>Adicionar 1</Text>
                          </Pressable>
                        </View>
                      ))}
                    </View>
                  </>
                )}
              </>
            )}
          </View>
        ) : (
          <>
        <View style={styles.toolbar}>
          <Text style={styles.sectionTitle}>Produtos ({products.length})</Text>
          <View style={styles.toolbarButtons}>
            {(['Bar', 'Cozinha'] as const).map((item) => (
              <Pressable
                key={item}
                style={[styles.button, sector === item ? styles.primaryButton : styles.secondaryButton]}
                onPress={() => {
                  setLoading(true);
                  setProducts([]);
                  setReviews([]);
                  setRejectedReviews([]);
                  setSector(item);
                }}
              >
                <Text style={sector === item ? styles.primaryButtonText : styles.secondaryButtonText}>{item}</Text>
              </Pressable>
            ))}
            <Pressable
              style={[styles.button, styles.secondaryButton]}
              onPress={() => {
                setLoading(true);
                setError('');
                void loadProducts();
              }}
              disabled={loading || busy}
            >
              <Text style={styles.secondaryButtonText}>Atualizar</Text>
            </Pressable>
            {isAdmin && (
              <Pressable style={[styles.button, styles.primaryButton]} onPress={openCreate} disabled={busy}>
                <Text style={styles.primaryButtonText}>Novo</Text>
              </Pressable>
            )}
          </View>
        </View>

        {error && !dialog && <Text style={styles.errorMessage}>{error}</Text>}
        {notice ? <Text style={styles.successMessage}>{notice}</Text> : null}

        {isAdmin && (
          <View style={styles.reviewPanel}>
            <Text style={styles.reviewTitle}>Consumo interno pendente · {sector}</Text>
            {reviews.length === 0 ? (
              <Text style={styles.emptyText}>Nenhuma revisão pendente.</Text>
            ) : reviews.map((review) => (
              <View style={styles.reviewRow} key={review.id}>
                <Text style={styles.reviewText}>
                  Produto {review.productId.slice(0, 8)} · saída de {review.quantity} un. · saldo {review.quantityAfter}
                </Text>
                <View style={styles.productActions}>
                  <Pressable
                    style={[styles.button, styles.secondaryButton]}
                    onPress={() => openReview(review, true)}
                    disabled={busy}
                  >
                    <Text style={styles.secondaryButtonText}>Aprovar</Text>
                  </Pressable>
                  <Pressable
                    style={[styles.button, styles.dangerButton]}
                    onPress={() => openReview(review, false)}
                    disabled={busy}
                  >
                    <Text style={styles.dangerButtonText}>Rejeitar</Text>
                  </Pressable>
                </View>
              </View>
            ))}
          </View>
        )}

        {isAdmin && rejectedReviews.length > 0 && (
          <View style={styles.reviewPanel}>
            <Text style={styles.reviewTitle}>Consumos rejeitados · {sector}</Text>
            {rejectedReviews.map((review) => (
              <View style={styles.reviewRow} key={review.id}>
                <Text style={styles.reviewText}>
                  Produto {review.productId.slice(0, 8)} · saída {review.quantity} un. · {review.reviewReason}
                </Text>
                <Pressable
                  style={[styles.button, styles.secondaryButton]}
                  onPress={() => openAdjustment(review)}
                  disabled={busy}
                >
                  <Text style={styles.secondaryButtonText}>Ajuste compensatório</Text>
                </Pressable>
              </View>
            ))}
          </View>
        )}

        {loading ? (
          <ActivityIndicator style={styles.loader} size="large" color="#193d31" />
        ) : products.length === 0 ? (
          <View style={styles.emptyCard}>
            <Text style={styles.emptyTitle}>Nenhum produto cadastrado</Text>
            <Text style={styles.emptyText}>Toque em “Novo” para cadastrar o primeiro produto.</Text>
          </View>
        ) : (
          products.map((product) => (
            <View key={product.id} style={styles.productCard}>
              <View style={styles.productHeading}>
                <View style={styles.productNameBlock}>
                  <Text style={styles.productName}>{product.name}</Text>
                  <Text style={styles.productType}>{product.type ?? 'Sem categoria comercial'}</Text>
                </View>
                <View style={styles.stockBadge}>
                  <Text style={styles.stockValue}>{product.quantity}</Text>
                  <Text style={styles.stockCaption}>unidades</Text>
                </View>
              </View>
              {sector === 'Bar' && (
                <Text style={styles.price}>
                  Preço de venda: {product.salePrice === null ? '—' : product.salePrice.toFixed(2)}
                </Text>
              )}
              <View style={styles.productActions}>
                {isAdmin && (
                  <>
                    <Pressable
                      style={[styles.button, styles.secondaryButton]}
                      onPress={() => openEdit(product)}
                      disabled={busy}
                    >
                      <Text style={styles.secondaryButtonText}>Editar</Text>
                    </Pressable>
                    <Pressable
                      style={[styles.button, styles.secondaryButton]}
                      onPress={() => openStock(product, 'entries')}
                      disabled={busy}
                    >
                      <Text style={styles.secondaryButtonText}>+ Entrada</Text>
                    </Pressable>
                  </>
                )}
                <Pressable
                  style={[styles.button, styles.secondaryButton]}
                  onPress={() => openStock(product, 'withdrawals')}
                  disabled={busy}
                >
                  <Text style={styles.secondaryButtonText}>− Retirada</Text>
                </Pressable>
                {isAdmin && (
                  <Pressable
                    style={[styles.button, styles.dangerButton]}
                    onPress={() => confirmDeactivate(product)}
                    disabled={busy}
                  >
                    <Text style={styles.dangerButtonText}>Inativar</Text>
                  </Pressable>
                )}
              </View>
            </View>
          ))
        )}
          </>
        )}
      </ScrollView>

      <Modal
        visible={dialog !== null}
        transparent
        animationType="fade"
        onRequestClose={() => {
          if (!busy) setDialog(null);
        }}
      >
        <KeyboardAvoidingView
          style={styles.modalBackdrop}
          behavior={Platform.OS === 'ios' ? 'padding' : undefined}
        >
          <View style={styles.modalCard}>
            <ScrollView keyboardShouldPersistTaps="handled">
              <Text style={styles.modalTitle}>
                {isCreating ? 'Novo produto' : ''}
                {isEditing ? 'Editar produto' : ''}
                {isStockDialog && (dialog.movement === 'entries' ? 'Registrar entrada' : 'Registrar retirada')}
                {dialog?.kind === 'review' && (dialog.approved ? 'Aprovar consumo interno' : 'Rejeitar consumo interno')}
                {dialog?.kind === 'adjustment' && 'Ajuste compensatório'}
              </Text>

              {isStockDialog ? (
                <>
                  <Text style={styles.modalDescription}>
                    {dialog.product.name} · saldo atual: {dialog.product.quantity}
                  </Text>
                  <Text style={styles.inputLabel}>Quantidade</Text>
                  <TextInput
                    style={styles.input}
                    value={stockQuantity}
                    onChangeText={setStockQuantity}
                    keyboardType="number-pad"
                    placeholder="Ex.: 1"
                    autoFocus
                  />
                  {dialog.movement === 'withdrawals' && (
                    <>
                      <Text style={styles.inputLabel}>Motivo da saída</Text>
                      <View style={styles.typeOptions}>
                        {stockExitReasons.map((reason) => (
                          <Pressable
                            key={reason}
                            style={[styles.typeOption, stockReason === reason && styles.typeOptionSelected]}
                            onPress={() => setStockReason(reason)}
                          >
                            <Text style={[styles.typeOptionText, stockReason === reason && styles.typeOptionTextSelected]}>
                              {reason}
                            </Text>
                          </Pressable>
                        ))}
                      </View>
                    </>
                  )}
                </>
              ) : dialog?.kind === 'review' ? (
                <>
                  <Text style={styles.modalDescription}>
                    Produto {dialog.review.productId.slice(0, 8)} · saída de {dialog.review.quantity} unidade(s).
                    {dialog.approved ? ' A aprovação não altera o saldo.' : ' A rejeição não desfaz a saída.'}
                  </Text>
                  <Text style={styles.inputLabel}>Motivo da revisão</Text>
                  <TextInput
                    style={styles.input}
                    value={reviewReason}
                    onChangeText={setReviewReason}
                    placeholder="Descreva a conferência"
                    multiline
                  />
                </>
              ) : dialog?.kind === 'adjustment' ? (
                <>
                  <Text style={styles.modalDescription}>
                    Ajuste ligado à saída {dialog.review.movementId}. Use positivo para entrada e negativo para retirada.
                  </Text>
                  <Text style={styles.inputLabel}>Delta inteiro</Text>
                  <TextInput
                    style={styles.input}
                    value={adjustmentDelta}
                    onChangeText={setAdjustmentDelta}
                    keyboardType="numbers-and-punctuation"
                    placeholder="Ex.: 1 ou -1"
                  />
                  <Text style={styles.inputLabel}>Justificativa</Text>
                  <TextInput
                    style={styles.input}
                    value={adjustmentJustification}
                    onChangeText={setAdjustmentJustification}
                    placeholder="Descreva a correção"
                    multiline
                  />
                </>
              ) : (
                <>
                  <Text style={styles.inputLabel}>Nome</Text>
                  <TextInput
                    style={styles.input}
                    value={form.name}
                    onChangeText={(name) => setForm((current) => ({ ...current, name }))}
                    placeholder="Nome do produto"
                    autoCapitalize="words"
                    autoFocus
                  />

                  {sector === 'Bar' ? (
                    <>
                      <Text style={styles.inputLabel}>Preço de venda</Text>
                      <TextInput
                        style={styles.input}
                        value={form.salePrice}
                        onChangeText={(salePrice) => setForm((current) => ({ ...current, salePrice }))}
                        keyboardType="decimal-pad"
                        placeholder="Ex.: 12,50"
                      />
                      <Text style={styles.inputLabel}>Tipo</Text>
                      <View style={styles.typeOptions}>
                        {productTypes.map((type) => (
                          <Pressable
                            key={type}
                            style={[styles.typeOption, form.type === type && styles.typeOptionSelected]}
                            onPress={() => setForm((current) => ({ ...current, type }))}
                          >
                            <Text style={[styles.typeOptionText, form.type === type && styles.typeOptionTextSelected]}>
                              {type}
                            </Text>
                          </Pressable>
                        ))}
                      </View>
                    </>
                  ) : (
                    <Text style={styles.modalDescription}>
                      Itens da cozinha não exigem preço nem categoria comercial.
                    </Text>
                  )}

                  {isCreating && (
                    <>
                      <Text style={styles.inputLabel}>Quantidade inicial</Text>
                      <TextInput
                        style={styles.input}
                        value={form.quantity}
                        onChangeText={(quantity) => setForm((current) => ({ ...current, quantity }))}
                        keyboardType="number-pad"
                        placeholder="0"
                      />
                    </>
                  )}
                  {isEditing && (
                    <Text style={styles.modalDescription}>
                      A quantidade não é alterada pela edição. Registre uma entrada ou retirada para ajustar o saldo.
                    </Text>
                  )}
                </>
              )}

              {error && <Text style={styles.errorMessage}>{error}</Text>}
              <View style={styles.modalActions}>
                <Pressable
                  style={[styles.button, styles.secondaryButton]}
                  onPress={() => setDialog(null)}
                  disabled={busy ||
                    (dialog?.kind === 'review' && !reviewReason.trim()) ||
                    (dialog?.kind === 'adjustment' &&
                      (!adjustmentDelta.trim() || !adjustmentJustification.trim()))}
                >
                  <Text style={styles.secondaryButtonText}>Cancelar</Text>
                </Pressable>
                <Pressable
                  style={[styles.button, styles.primaryButton]}
                  onPress={() => void submitDialog()}
                  disabled={busy}
                >
                  <Text style={styles.primaryButtonText}>{busy ? 'Salvando…' : 'Salvar'}</Text>
                </Pressable>
              </View>
            </ScrollView>
          </View>
        </KeyboardAvoidingView>
      </Modal>
    </View>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: '#f6f5f0',
  },
  authLoading: {
    alignItems: 'center',
    justifyContent: 'center',
  },
  loginScreen: {
    justifyContent: 'center',
    padding: 20,
  },
  loginCard: {
    padding: 24,
    borderWidth: 1,
    borderColor: '#e4e6df',
    borderRadius: 12,
    backgroundColor: '#fff',
  },
  loginTitle: {
    marginBottom: 5,
    color: '#172a24',
    fontFamily: 'Georgia',
    fontSize: 30,
  },
  loginButton: {
    marginTop: 4,
  },
  content: {
    paddingHorizontal: 20,
    paddingTop: 28,
    paddingBottom: 40,
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 14,
    marginBottom: 28,
  },
  brandMark: {
    width: 46,
    height: 46,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: 14,
    backgroundColor: '#193d31',
  },
  brandLetter: {
    color: '#f7f4e9',
    fontFamily: 'Georgia',
    fontSize: 25,
  },
  headerText: {
    flex: 1,
  },
  eyebrow: {
    marginBottom: 4,
    color: '#a26b32',
    fontSize: 10,
    fontWeight: '700',
    letterSpacing: 1.5,
  },
  title: {
    color: '#172a24',
    fontFamily: 'Georgia',
    fontSize: 30,
  },
  subtitle: {
    marginTop: 3,
    color: '#68756e',
    fontSize: 13,
  },
  toolbar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 8,
    marginBottom: 14,
  },
  toolbarButtons: {
    flexDirection: 'row',
    gap: 7,
  },
  sectionTitle: {
    flexShrink: 1,
    color: '#172a24',
    fontSize: 17,
    fontWeight: '700',
  },
  button: {
    minHeight: 38,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 12,
    borderWidth: 1,
    borderRadius: 8,
  },
  primaryButton: {
    borderColor: '#193d31',
    backgroundColor: '#193d31',
  },
  primaryButtonText: {
    color: '#fff',
    fontSize: 12,
    fontWeight: '700',
  },
  secondaryButton: {
    borderColor: '#dfe3dd',
    backgroundColor: '#fff',
  },
  secondaryButtonText: {
    color: '#263d33',
    fontSize: 12,
    fontWeight: '600',
  },
  dangerButton: {
    borderColor: '#f0d7d2',
    backgroundColor: '#fff',
  },
  dangerButtonText: {
    color: '#a43e32',
    fontSize: 12,
    fontWeight: '600',
  },
  loader: {
    marginTop: 70,
  },
  emptyCard: {
    alignItems: 'center',
    padding: 28,
    borderWidth: 1,
    borderColor: '#e4e6df',
    borderRadius: 12,
    backgroundColor: '#fff',
  },
  emptyTitle: {
    color: '#172a24',
    fontSize: 16,
    fontWeight: '700',
  },
  emptyText: {
    marginTop: 8,
    color: '#68756e',
    fontSize: 13,
    textAlign: 'center',
  },
  productCard: {
    marginBottom: 12,
    padding: 16,
    borderWidth: 1,
    borderColor: '#e4e6df',
    borderRadius: 12,
    backgroundColor: '#fff',
  },
  reviewPanel: {
    marginBottom: 18,
    padding: 16,
    borderWidth: 1,
    borderColor: '#e4e6df',
    borderRadius: 12,
    backgroundColor: '#fff',
  },
  reviewTitle: {
    marginBottom: 10,
    color: '#172a24',
    fontSize: 15,
    fontWeight: '700',
  },
  reviewRow: {
    gap: 10,
    paddingVertical: 12,
    borderTopWidth: 1,
    borderTopColor: '#edf0eb',
  },
  inlineForm: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
  },
  inlineInput: {
    flex: 1,
  },
  inlineTitle: {
    flex: 1,
    marginBottom: 0,
  },
  orderSelect: {
    marginTop: 8,
    padding: 12,
    borderWidth: 1,
    borderColor: '#edf0eb',
    borderRadius: 8,
  },
  orderSelectActive: {
    borderColor: '#193d31',
    backgroundColor: '#eef4ef',
  },
  orderItemRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 10,
    paddingVertical: 11,
    borderTopWidth: 1,
    borderTopColor: '#edf0eb',
  },
  adjustmentText: {
    marginTop: 4,
    color: '#8d3026',
    fontSize: 11,
  },
  dishEditButton: {
    alignSelf: 'flex-start',
    marginTop: 6,
  },
  orderTotal: {
    marginTop: 12,
    marginBottom: 12,
    color: '#172a24',
    fontSize: 17,
    fontWeight: '700',
  },
  reviewText: {
    color: '#4e6056',
    fontSize: 13,
    lineHeight: 19,
  },
  productHeading: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 12,
  },
  productNameBlock: {
    flex: 1,
  },
  productName: {
    color: '#172a24',
    fontSize: 17,
    fontWeight: '700',
  },
  productType: {
    marginTop: 4,
    color: '#68756e',
    fontSize: 12,
  },
  stockBadge: {
    minWidth: 74,
    alignItems: 'center',
    paddingHorizontal: 10,
    paddingVertical: 6,
    borderRadius: 9,
    backgroundColor: '#eef4ef',
  },
  stockValue: {
    color: '#193d31',
    fontSize: 18,
    fontWeight: '700',
  },
  stockCaption: {
    color: '#68756e',
    fontSize: 10,
  },
  price: {
    marginTop: 12,
    marginBottom: 14,
    color: '#4e6056',
    fontSize: 13,
  },
  productActions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 7,
  },
  errorMessage: {
    marginBottom: 12,
    padding: 11,
    borderWidth: 1,
    borderColor: '#f0d7d2',
    borderRadius: 8,
    backgroundColor: '#fff5f3',
    color: '#8d3026',
    fontSize: 13,
    lineHeight: 19,
  },
  successMessage: {
    marginBottom: 12,
    padding: 11,
    borderWidth: 1,
    borderColor: '#d5e8dc',
    borderRadius: 8,
    backgroundColor: '#f1faf4',
    color: '#245c39',
    fontSize: 13,
  },
  modalBackdrop: {
    flex: 1,
    justifyContent: 'center',
    padding: 20,
    backgroundColor: 'rgba(16, 28, 23, 0.48)',
  },
  modalCard: {
    maxHeight: '90%',
    padding: 20,
    borderRadius: 12,
    backgroundColor: '#fff',
  },
  modalTitle: {
    marginBottom: 18,
    color: '#172a24',
    fontSize: 20,
    fontWeight: '700',
  },
  modalDescription: {
    marginBottom: 14,
    color: '#68756e',
    fontSize: 13,
    lineHeight: 20,
  },
  inputLabel: {
    marginBottom: 7,
    color: '#33483e',
    fontSize: 13,
    fontWeight: '600',
  },
  input: {
    minHeight: 44,
    marginBottom: 16,
    paddingHorizontal: 11,
    borderWidth: 1,
    borderColor: '#d9dfd9',
    borderRadius: 7,
    color: '#172a24',
    fontSize: 15,
  },
  typeOptions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 7,
    marginBottom: 16,
  },
  typeOption: {
    paddingHorizontal: 12,
    paddingVertical: 9,
    borderWidth: 1,
    borderColor: '#d9dfd9',
    borderRadius: 7,
    backgroundColor: '#fff',
  },
  typeOptionSelected: {
    borderColor: '#193d31',
    backgroundColor: '#eef4ef',
  },
  typeOptionText: {
    color: '#52635a',
    fontSize: 12,
  },
  typeOptionTextSelected: {
    color: '#193d31',
    fontWeight: '700',
  },
  modalActions: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
    gap: 8,
    marginTop: 8,
  },
});
