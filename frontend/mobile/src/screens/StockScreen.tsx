import { useCallback, useEffect, useMemo, useState } from 'react';
import { Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import {
  ApiError,
  changeProductStock,
  compensateStock,
  createSectorProduct,
  deactivateSectorProduct,
  getActiveCatalogCacheFallback,
  getPendingReviews,
  getRejectedReviews,
  getSectorProducts,
  isValidProductImageInput,
  productTypes,
  reviewInternalConsumption,
  stockExitReasons,
  updateSectorProduct,
  type InternalConsumptionReview,
  type Product,
  type ProductType,
  type StockExitReason,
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
  Segmented,
  Sheet,
  TextField,
} from '@/ui/components';
import { formatBRL, formatDateTimeSaoPaulo, parseDecimal } from '@/ui/format';
import {
  LOW_STOCK_THRESHOLD,
  ProductFilterControls,
  ProductThumb,
  filterProducts,
  type ProductCategoryFilter,
  type ProductStockFilter,
} from '@/ui/productMedia';
import { colors, radius, sizes, space } from '@/ui/theme';

type Props = {
  user: { id: string; email: string; roles: string[] } | null;
  isAdmin: boolean;
};

type StockDialog =
  | { kind: 'create' }
  | { kind: 'edit'; product: Product }
  | { kind: 'image'; product: Product }
  | { kind: 'stock'; product: Product; movement: 'entries' | 'withdrawals' }
  | { kind: 'review'; review: InternalConsumptionReview; approved: boolean }
  | { kind: 'adjustment'; review: InternalConsumptionReview };

const REASON_LABELS: Record<StockExitReason, string> = {
  Venda: 'Venda',
  ConsumoInterno: 'Consumo interno',
  Perda: 'Perda',
};

const REASON_HINTS: Record<StockExitReason, string> = {
  Venda: 'Saída comercial avulsa sem comanda',
  ConsumoInterno: 'Registra saída e envia para conferência do Admin',
  Perda: 'Quebra, vencimento ou desperdício',
};

const SECTOR_OPTIONS: readonly { value: StockSector; label: string }[] = [
  { value: 'Bar', label: 'Bar' },
  { value: 'Cozinha', label: 'Cozinha' },
];

export default function StockScreen({ isAdmin }: Props) {
  const [view, setView] = useState<'products' | 'reviews'>('products');
  const [sector, setSector] = useState<StockSector>('Bar');
  const [products, setProducts] = useState<Product[]>([]);
  const [reviews, setReviews] = useState<InternalConsumptionReview[]>([]);
  const [rejectedReviews, setRejectedReviews] = useState<InternalConsumptionReview[]>([]);
  const [dialog, setDialog] = useState<StockDialog | null>(null);
  const [searchQuery, setSearchQuery] = useState('');
  const [categoryFilter, setCategoryFilter] =
    useState<ProductCategoryFilter>('Todas');
  const [stockFilter, setStockFilter] = useState<ProductStockFilter>('all');
  const [form, setForm] = useState<{
    name: string;
    quantity: string;
    salePrice: string;
    type: ProductType;
    imageUrl: string;
  }>({
    name: '',
    quantity: '0',
    salePrice: '',
    type: 'Bebidas',
    imageUrl: '',
  });
  const [stockQuantity, setStockQuantity] = useState('');
  const [stockReason, setStockReason] = useState<StockExitReason>('Perda');
  const [reviewReason, setReviewReason] = useState('');
  const [adjustmentDelta, setAdjustmentDelta] = useState('');
  const [adjustmentJustification, setAdjustmentJustification] = useState('');
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [staleCacheAt, setStaleCacheAt] = useState<string | null>(null);
  const [manageTarget, setManageTarget] = useState<Product | null>(null);
  const [showImageLinkInput, setShowImageLinkInput] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [dialogError, setDialogError] = useState('');
  const [notice, setNotice] = useState('');

  const productNames = useMemo(() => {
    const map = new Map<string, string>();
    for (const product of products) map.set(product.id, product.name);
    return map;
  }, [products]);

  const filteredProducts = useMemo(
    () =>
      filterProducts(products, {
        query: searchQuery,
        category: sector === 'Bar' ? categoryFilter : 'Todas',
        stockFilter,
      }),
    [products, searchQuery, sector, categoryFilter, stockFilter],
  );

  function resetFilters() {
    setSearchQuery('');
    setCategoryFilter('Todas');
    setStockFilter('all');
  }

  const loadProducts = useCallback(async () => {
    try {
      setProducts(await getSectorProducts(sector));
      setStaleCacheAt(getActiveCatalogCacheFallback()[sector]);
      if (isAdmin) {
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
      if (!(loadError instanceof ApiError && loadError.status === 401)) {
        setError(
          loadError instanceof Error
            ? loadError.message
            : 'Não foi possível carregar os produtos.',
        );
      }
    } finally {
      setLoading(false);
    }
  }, [sector, isAdmin]);

  useEffect(() => {
    async function load() {
      await loadProducts();
    }
    void load();
  }, [loadProducts]);

  function resetDialog() {
    setDialog(null);
    setDialogError('');
  }

  async function submitDialog() {
    if (!dialog) return;

    setBusy(true);
    setDialogError('');
    setNotice('');

    try {
      if (dialog.kind === 'create') {
        const quantity = parseDecimal(form.quantity);
        if (!form.name.trim()) throw new Error('Informe o nome do produto.');
        if (!Number.isInteger(quantity) || quantity < 0) {
          throw new Error('A quantidade inicial deve ser um número inteiro maior ou igual a zero.');
        }
        const salePrice = sector === 'Bar'
          ? (form.salePrice.trim() ? parseDecimal(form.salePrice) : null)
          : null;
        if (salePrice !== null && (!Number.isFinite(salePrice) || salePrice <= 0)) {
          throw new Error('Informe um preço de venda maior que zero.');
        }
        const trimmedImageUrl = form.imageUrl.trim();
        if (trimmedImageUrl && !isValidProductImageInput(trimmedImageUrl)) {
          throw new Error('Informe uma URL de imagem http(s) válida.');
        }
        await createSectorProduct(sector, {
          name: form.name.trim(),
          salePrice,
          type: sector === 'Bar' ? form.type : null,
          quantity,
          imageUrl: trimmedImageUrl || null,
        });
        setNotice('Produto cadastrado.');
      } else if (dialog.kind === 'edit') {
        const salePrice = sector === 'Bar'
          ? (form.salePrice.trim() ? parseDecimal(form.salePrice) : null)
          : null;
        if (!form.name.trim()) throw new Error('Informe o nome do produto.');
        if (salePrice !== null && (!Number.isFinite(salePrice) || salePrice <= 0)) {
          throw new Error('Informe um preço de venda maior que zero.');
        }
        const trimmedImageUrl = form.imageUrl.trim();
        if (trimmedImageUrl && !isValidProductImageInput(trimmedImageUrl)) {
          throw new Error('Informe uma URL de imagem http(s) válida.');
        }
        await updateSectorProduct(sector, dialog.product.id, {
          name: form.name.trim(),
          salePrice,
          type: sector === 'Bar' ? form.type : null,
          imageUrl: trimmedImageUrl || null,
        });
        setNotice('Produto atualizado.');
      } else if (dialog.kind === 'image') {
        const trimmedImageUrl = form.imageUrl.trim();
        if (trimmedImageUrl && !isValidProductImageInput(trimmedImageUrl)) {
          throw new Error('Informe uma URL de imagem http(s) válida.');
        }
        await updateSectorProduct(sector, dialog.product.id, {
          name: dialog.product.name,
          salePrice: sector === 'Bar' ? dialog.product.salePrice : null,
          type: sector === 'Bar' ? dialog.product.type : null,
          imageUrl: trimmedImageUrl || null,
        });
        setNotice(
          trimmedImageUrl
            ? 'Foto do produto atualizada.'
            : 'Foto do produto removida.',
        );
      } else if (dialog.kind === 'stock') {
        const quantity = parseDecimal(stockQuantity);
        if (!Number.isInteger(quantity) || quantity <= 0) {
          throw new Error('Informe uma quantidade inteira maior que zero.');
        }
        await changeProductStock(
          sector,
          dialog.product.id,
          dialog.movement,
          quantity,
          dialog.movement === 'withdrawals' ? stockReason : undefined,
        );
        setNotice(
          dialog.movement === 'entries'
            ? 'Entrada registrada.'
            : 'Retirada registrada.',
        );
      } else if (dialog.kind === 'review') {
        if (!reviewReason.trim()) {
          throw new Error('Descreva o motivo da revisão.');
        }
        await reviewInternalConsumption(
          sector,
          dialog.review.id,
          dialog.approved,
          reviewReason.trim(),
        );
        setNotice(
          dialog.approved
            ? 'Consumo interno aprovado.'
            : 'Consumo interno rejeitado; o saldo não foi alterado.',
        );
      } else {
        const delta = parseDecimal(adjustmentDelta);
        if (!Number.isInteger(delta) || delta === 0) {
          throw new Error('Informe um ajuste inteiro diferente de zero.');
        }
        if (!adjustmentJustification.trim()) {
          throw new Error('Descreva a justificativa do ajuste.');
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

      resetDialog();
      await loadProducts();
    } catch (saveError) {
      if (saveError instanceof ApiError && saveError.status === 401) {
        return;
      }
      setDialogError(
        saveError instanceof Error
          ? saveError.message
          : 'Não foi possível salvar a alteração.',
      );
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
      if (!(deactivateError instanceof ApiError && deactivateError.status === 401)) {
        setError(
          deactivateError instanceof Error
            ? deactivateError.message
            : 'Não foi possível inativar o produto.',
        );
      }
    } finally {
      setBusy(false);
    }
  }

  function confirmDeactivate(product: Product) {
    Alert.alert(
      'Inativar produto?',
      `${product.name} deixará de aparecer na lista. O histórico será mantido.`,
      [
        { text: 'Cancelar', style: 'cancel' },
        {
          text: 'Inativar',
          style: 'destructive',
          onPress: () => void deactivate(product),
        },
      ],
    );
  }

  function openCreate() {
    setForm({
      name: '',
      quantity: '0',
      salePrice: '',
      type: 'Bebidas',
      imageUrl: '',
    });
    setShowImageLinkInput(false);
    setDialogError('');
    setDialog({ kind: 'create' });
  }

  function openEdit(product: Product) {
    const existingUrl = product.imageUrl ?? '';
    setForm({
      name: product.name,
      quantity: String(product.quantity),
      salePrice: product.salePrice === null ? '' : String(product.salePrice),
      type: product.type ?? 'Bebidas',
      imageUrl: existingUrl,
    });
    setShowImageLinkInput(Boolean(existingUrl.trim()));
    setDialogError('');
    setDialog({ kind: 'edit', product });
  }

  function openImage(product: Product) {
    const existingUrl = product.imageUrl ?? '';
    setForm({
      name: product.name,
      quantity: String(product.quantity),
      salePrice: product.salePrice === null ? '' : String(product.salePrice),
      type: product.type ?? 'Bebidas',
      imageUrl: existingUrl,
    });
    setShowImageLinkInput(true);
    setDialogError('');
    setDialog({ kind: 'image', product });
  }

  function openStock(product: Product, movement: 'entries' | 'withdrawals') {
    setStockQuantity('');
    setStockReason('Perda');
    setDialogError('');
    setDialog({ kind: 'stock', product, movement });
  }

  function openReview(review: InternalConsumptionReview, approved: boolean) {
    setReviewReason(approved ? 'Consumo conferido' : '');
    setDialogError('');
    setDialog({ kind: 'review', review, approved });
  }

  function openAdjustment(review: InternalConsumptionReview) {
    setAdjustmentDelta('');
    setAdjustmentJustification('');
    setDialogError('');
    setDialog({ kind: 'adjustment', review });
  }

  function productLabel(productId: string) {
    return productNames.get(productId) ?? 'Produto inativo no catálogo';
  }

  const isCreating = dialog?.kind === 'create';
  const isEditing = dialog?.kind === 'edit';

  const dialogTitle = isCreating
    ? 'Novo produto'
    : isEditing
      ? 'Editar produto'
      : dialog?.kind === 'image'
        ? `Foto · ${dialog.product.name}`
        : dialog?.kind === 'stock'
        ? dialog.movement === 'entries'
          ? 'Registrar entrada'
          : 'Registrar retirada'
        : dialog?.kind === 'review'
          ? dialog.approved
            ? 'Aprovar consumo interno'
            : 'Rejeitar consumo interno'
          : 'Ajuste compensatório';

  const submitLabel = dialog?.kind === 'stock'
    ? dialog.movement === 'entries'
      ? 'Registrar entrada'
      : 'Registrar retirada'
    : dialog?.kind === 'review'
      ? dialog.approved
        ? 'Aprovar'
        : 'Rejeitar'
      : 'Salvar';

  return (
    <View style={styles.screen}>
      <ScreenScroll
        refreshing={refreshing}
        onRefresh={() => {
          setRefreshing(true);
          setError('');
          void loadProducts().finally(() => setRefreshing(false));
        }}
      >
        <ScreenHeader
          eyebrow="Operação"
          title="Estoque"
          intro={
            isAdmin
              ? 'Saldo por setor, movimentos com motivo e revisão do consumo interno.'
              : 'Saldo por setor e retiradas com motivo registrado.'
          }
          topRight={
            <IconButton
              icon="refresh"
              accessibilityLabel="Atualizar estoque"
              onPress={() => {
                setLoading(true);
                setError('');
                void loadProducts();
              }}
              disabled={loading || busy}
            />
          }
          actions={
            isAdmin ? (
              <Button
                label="Novo produto"
                variant="primary"
                onPress={openCreate}
                disabled={busy}
              />
            ) : undefined
          }
        />

        {staleCacheAt ? (
          <Banner kind="warning">
            Catálogo carregado do cache local (salvo em{' '}
            {formatDateTimeSaoPaulo(staleCacheAt)}) — dados possivelmente
            desatualizados. Movimentações exigem conexão.
          </Banner>
        ) : null}
        {error ? <Banner kind="error">{error}</Banner> : null}
        {notice ? <Banner kind="success">{notice}</Banner> : null}

        <View style={styles.controls}>
          <Segmented
            label="Setor"
            options={SECTOR_OPTIONS}
            value={sector}
            onChange={(next) => {
              setLoading(true);
              resetFilters();
              setSector(next);
              setError('');
              setNotice('');
            }}
          />
          {isAdmin ? (
            <Segmented
              label="Visão"
              options={[
                { value: 'products', label: 'Produtos' },
                { value: 'reviews', label: 'Consumo interno' },
              ]}
              value={view}
              onChange={(next) => {
                setView(next);
                setError('');
                setNotice('');
              }}
            />
          ) : null}
        </View>

        {isAdmin && view === 'products' && reviews.length > 0 ? (
          <Panel
            kicker={sector}
            title={`${reviews.length} consumo(s) aguardando revisão`}
            action={
              <Button
                label="Revisar"
                onPress={() => setView('reviews')}
                variant="ghost"
              />
            }
          >
            <Row
              first
              meta={
                <Text style={styles.rowMeta}>
                  A aprovação não altera o saldo; a rejeição não desfaz a saída.
                </Text>
              }
            />
          </Panel>
        ) : null}

        {view === 'reviews' ? (
          <>
            <Panel
              kicker={sector}
              title="Consumos pendentes"
              action={<Badge tone="amber">{reviews.length}</Badge>}
            >
              {loading ? (
                <LoadingState />
              ) : reviews.length === 0 ? (
                <EmptyState title="Nenhuma revisão pendente" />
              ) : (
                reviews.map((review, index) => (
                  <Row
                    key={review.id}
                    first={index === 0}
                    title={<Text style={styles.rowTitle}>{productLabel(review.productId)}</Text>}
                    meta={
                      <Text style={styles.rowMeta}>
                        Saída de {review.quantity} un. · saldo {review.quantityAfter} un.
                      </Text>
                    }
                    actions={
                      <>
                        <Button
                          label="Aprovar"
                          variant="primary"
                          onPress={() => openReview(review, true)}
                          disabled={busy}
                        />
                        <Button
                          label="Rejeitar"
                          variant="secondary"
                          onPress={() => openReview(review, false)}
                          disabled={busy}
                        />
                      </>
                    }
                  />
                ))
              )}
            </Panel>

            {rejectedReviews.length > 0 ? (
              <Panel
                kicker={sector}
                title="Consumos rejeitados"
                action={<Badge tone="danger">{rejectedReviews.length}</Badge>}
              >
                {rejectedReviews.map((review, index) => (
                  <Row
                    key={review.id}
                    first={index === 0}
                    title={<Text style={styles.rowTitle}>{productLabel(review.productId)}</Text>}
                    meta={
                      <Text style={styles.rowMeta}>
                        Saída de {review.quantity} un.
                        {review.reviewReason ? ` · ${review.reviewReason}` : ''}
                      </Text>
                    }
                    actions={
                      <Button
                        label="Ajustar saldo"
                        onPress={() => openAdjustment(review)}
                        disabled={busy}
                      />
                    }
                  />
                ))}
              </Panel>
            ) : null}
          </>
        ) : (
          <Panel
            kicker={sector}
            title="Produtos"
            action={<Badge>{products.length}</Badge>}
            footer={
              <Text style={styles.panelFootText}>
                Preço de venda existe apenas no Bar. A Cozinha não movimenta saldo
                ao vender pratos.
              </Text>
            }
          >
            {!loading && products.length > 0 ? (
              <ProductFilterControls
                query={searchQuery}
                onQueryChange={setSearchQuery}
                placeholder={
                  sector === 'Bar'
                    ? 'Buscar no Bar (ex.: coca, água)…'
                    : 'Buscar insumo na Cozinha…'
                }
                showCategories={sector === 'Bar'}
                category={categoryFilter}
                onCategoryChange={setCategoryFilter}
                showStockFilter
                stockFilter={stockFilter}
                onStockFilterChange={setStockFilter}
                totalCount={products.length}
                filteredCount={filteredProducts.length}
              />
            ) : null}

            {loading ? (
              <LoadingState />
            ) : products.length === 0 ? (
              <EmptyState
                title="Nenhum produto cadastrado"
                description={
                  isAdmin
                    ? 'Use “Novo produto” para cadastrar o primeiro item deste setor.'
                    : 'Solicite ao Admin o cadastro dos produtos deste setor.'
                }
              />
            ) : filteredProducts.length === 0 ? (
              <View style={styles.emptyFilterBlock}>
                <EmptyState
                  title="Nenhum produto encontrado"
                  description="Nenhum item corresponde à busca ou aos filtros ativos."
                />
                <Button label="Limpar filtros" onPress={resetFilters} />
              </View>
            ) : (
              filteredProducts.map((product, index) => (
                <Row
                  key={product.id}
                  first={index === 0}
                  title={
                    <View style={styles.productLead}>
                      <ProductThumb
                        name={product.name}
                        imageUrl={product.imageUrl}
                        type={product.type}
                        sector={product.sector}
                      />
                      <View style={styles.productLeadCopy}>
                        <Text style={styles.productName}>{product.name}</Text>
                        <Text style={styles.rowMeta}>
                          {product.type ??
                            (sector === 'Bar'
                              ? 'Sem categoria comercial'
                              : 'Insumo')}
                          {product.salePrice !== null
                            ? ` · ${formatBRL(product.salePrice)}`
                            : ''}
                        </Text>
                      </View>
                    </View>
                  }
                  value={
                    <View style={styles.stockValue}>
                      <Text style={styles.stockNumber}>{product.quantity}</Text>
                      <Text style={styles.stockCaption}>unidades</Text>
                      {product.quantity <= 0 ? (
                        <Badge tone="danger">Sem saldo</Badge>
                      ) : product.quantity <= LOW_STOCK_THRESHOLD ? (
                        <Badge tone="amber">Baixo</Badge>
                      ) : null}
                    </View>
                  }
                  actions={
                    <>
                      {isAdmin ? (
                        <Button
                          label="+ Entrada"
                          onPress={() => openStock(product, 'entries')}
                          disabled={busy}
                        />
                      ) : null}
                      <Button
                        label="− Retirada"
                        onPress={() => openStock(product, 'withdrawals')}
                        disabled={busy}
                      />
                      {isAdmin ? (
                        <IconButton
                          icon="more"
                          accessibilityLabel={`Mais ações para ${product.name}`}
                          onPress={() => setManageTarget(product)}
                          disabled={busy}
                        />
                      ) : null}
                    </>
                  }
                />
              ))
            )}
          </Panel>
        )}
      </ScreenScroll>

      <Sheet
        visible={dialog !== null}
        title={dialogTitle}
        onClose={resetDialog}
        busy={busy}
        description={
          dialog?.kind === 'stock'
            ? `${dialog.product.name} · saldo atual: ${dialog.product.quantity} un.`
            : dialog?.kind === 'review'
              ? `${productLabel(dialog.review.productId)} · saída de ${dialog.review.quantity} unidade(s). ${dialog.approved ? 'A aprovação não altera o saldo.' : 'A rejeição não desfaz a saída.'}`
              : dialog?.kind === 'adjustment'
                ? 'Correção ligada à saída rejeitada. Positivo entra, negativo retira.'
                : undefined
        }
        footer={
          <>
            <Button label="Cancelar" onPress={resetDialog} disabled={busy} />
            <Button
              label={submitLabel}
              variant={dialog?.kind === 'review' && !dialog.approved ? 'danger' : 'primary'}
              onPress={() => void submitDialog()}
              busy={busy}
            />
          </>
        }
      >
        {dialogError ? <Banner kind="error">{dialogError}</Banner> : null}

        {dialog?.kind === 'stock' ? (
          <>
            <TextField
              label="Quantidade"
              value={stockQuantity}
              onChangeText={setStockQuantity}
              keyboardType="number-pad"
              placeholder="Ex.: 1"
              autoFocus
            />
            {dialog.movement === 'withdrawals' ? (
              <View style={styles.fieldBlock}>
                <FieldLabel>Motivo da saída</FieldLabel>
                <View
                  style={styles.reasonList}
                  accessibilityRole="radiogroup"
                  accessibilityLabel="Motivo da saída"
                >
                  {stockExitReasons.map((reason) => {
                    const selected = stockReason === reason;
                    return (
                      <Pressable
                        key={reason}
                        onPress={() => setStockReason(reason)}
                        accessibilityRole="radio"
                        accessibilityState={{ checked: selected }}
                        style={[
                          styles.reasonOption,
                          selected && styles.reasonOptionSelected,
                        ]}
                      >
                        <View
                          style={[
                            styles.reasonRadio,
                            selected && styles.reasonRadioSelected,
                          ]}
                        />
                        <View style={styles.reasonCopy}>
                          <Text
                            style={[
                              styles.reasonTitle,
                              selected && styles.reasonTitleSelected,
                            ]}
                          >
                            {REASON_LABELS[reason]}
                          </Text>
                          <Text style={styles.reasonHint}>
                            {REASON_HINTS[reason]}
                          </Text>
                        </View>
                      </Pressable>
                    );
                  })}
                </View>
              </View>
            ) : null}
          </>
        ) : dialog?.kind === 'review' ? (
          <TextField
            label="Motivo da revisão"
            value={reviewReason}
            onChangeText={setReviewReason}
            placeholder="Descreva a conferência"
            multiline
            autoFocus
          />
        ) : dialog?.kind === 'adjustment' ? (
          <>
            <TextField
              label="Delta inteiro"
              value={adjustmentDelta}
              onChangeText={setAdjustmentDelta}
              keyboardType="numbers-and-punctuation"
              placeholder="Ex.: 1 ou -1"
              autoFocus
            />
            <TextField
              label="Justificativa"
              value={adjustmentJustification}
              onChangeText={setAdjustmentJustification}
              placeholder="Descreva a correção"
              multiline
            />
          </>
        ) : dialog?.kind === 'image' ? (
          <>
            <View style={styles.imagePreviewRow}>
              <ProductThumb
                name={dialog.product.name}
                imageUrl={form.imageUrl}
                type={dialog.product.type}
                sector={dialog.product.sector}
                size="lg"
              />
              <View style={styles.productLeadCopy}>
                <Text style={styles.rowTitle}>{dialog.product.name}</Text>
                <Text style={styles.rowMeta}>
                  {form.imageUrl.trim()
                    ? 'Miniatura ativa na lista e nos pedidos'
                    : 'Sem URL — exibe o selo visual da categoria'}
                </Text>
              </View>
              {form.imageUrl.trim() ? (
                <Button
                  label="Remover"
                  variant="ghost"
                  onPress={() =>
                    setForm((current) => ({ ...current, imageUrl: '' }))
                  }
                  disabled={busy}
                />
              ) : null}
            </View>

            <TextField
              label="Link da foto"
              value={form.imageUrl}
              onChangeText={(imageUrl) =>
                setForm((current) => ({ ...current, imageUrl }))
              }
              placeholder="https://exemplo.com/produto.webp"
              hint="Endereço web http(s) da imagem do produto."
              autoCapitalize="none"
              autoComplete="off"
              maxLength={500}
              autoFocus
            />
          </>
        ) : (
          <>
            <TextField
              label="Nome"
              value={form.name}
              onChangeText={(name) => setForm((current) => ({ ...current, name }))}
              placeholder="Nome do produto"
              autoCapitalize="words"
              autoFocus
            />
            {sector === 'Bar' ? (
              <>
                <TextField
                  label="Preço de venda"
                  value={form.salePrice}
                  onChangeText={(salePrice) =>
                    setForm((current) => ({ ...current, salePrice }))
                  }
                  keyboardType="numeric"
                  placeholder="Ex.: 12,50"
                />
                <View style={styles.fieldBlock}>
                  <FieldLabel>Tipo</FieldLabel>
                  <Segmented
                    label="Tipo do produto"
                    options={productTypes.map((item) => ({ value: item, label: item }))}
                    value={form.type}
                    onChange={(next) =>
                      setForm((current) => ({ ...current, type: next }))
                    }
                  />
                </View>
              </>
            ) : (
              <Text style={styles.sheetNote}>
                Itens da Cozinha não exigem preço nem categoria comercial.
              </Text>
            )}

            <View style={styles.uploaderCard}>
              <View style={styles.imagePreviewRow}>
                <ProductThumb
                  name={form.name || 'Produto'}
                  imageUrl={form.imageUrl}
                  type={sector === 'Bar' ? form.type : null}
                  sector={sector}
                  size="lg"
                />
                <View style={styles.productLeadCopy}>
                  <Text style={styles.rowTitle}>Foto do produto</Text>
                  <Text style={styles.rowMeta}>
                    {form.imageUrl.trim()
                      ? 'Imagem ativa na listagem e nos pedidos'
                      : 'Opcional — sem foto, exibe o selo da categoria'}
                  </Text>
                </View>
                {form.imageUrl.trim() ? (
                  <Button
                    label="Remover"
                    variant="ghost"
                    onPress={() =>
                      setForm((current) => ({ ...current, imageUrl: '' }))
                    }
                    disabled={busy}
                  />
                ) : !showImageLinkInput ? (
                  <Button
                    label="Usar link"
                    variant="secondary"
                    onPress={() => setShowImageLinkInput(true)}
                    disabled={busy}
                  />
                ) : null}
              </View>

              {showImageLinkInput ? (
                <TextField
                  label="Link da foto (opcional)"
                  value={form.imageUrl}
                  onChangeText={(imageUrl) =>
                    setForm((current) => ({ ...current, imageUrl }))
                  }
                  placeholder="https://exemplo.com/produto.webp"
                  autoCapitalize="none"
                  autoComplete="off"
                  maxLength={500}
                />
              ) : null}
            </View>

            {isCreating ? (
              <TextField
                label="Quantidade inicial"
                value={form.quantity}
                onChangeText={(quantity) =>
                  setForm((current) => ({ ...current, quantity }))
                }
                keyboardType="number-pad"
                placeholder="0"
              />
            ) : (
              <Text style={styles.sheetNote}>
                A quantidade não muda pela edição. Registre uma entrada ou retirada
                para ajustar o saldo.
              </Text>
            )}
          </>
        )}
      </Sheet>

      <Sheet
        visible={manageTarget !== null}
        title={manageTarget?.name ?? 'Gerenciar produto'}
        description="Escolha uma opção para atualizar o cadastro deste item."
        onClose={() => setManageTarget(null)}
        busy={busy}
        footer={
          <Button
            label="Fechar"
            variant="ghost"
            onPress={() => setManageTarget(null)}
            disabled={busy}
          />
        }
      >
        {manageTarget ? (
          <View style={styles.manageActions}>
            <Button
              label="Editar nome, preço e tipo"
              variant="secondary"
              onPress={() => {
                const target = manageTarget;
                setManageTarget(null);
                openEdit(target);
              }}
              disabled={busy}
            />
            <Button
              label={
                manageTarget.imageUrl
                  ? 'Alterar foto do produto'
                  : 'Definir foto do produto'
              }
              variant="secondary"
              onPress={() => {
                const target = manageTarget;
                setManageTarget(null);
                openImage(target);
              }}
              disabled={busy}
            />
            <Button
              label="Inativar produto"
              variant="secondary"
              onPress={() => {
                const target = manageTarget;
                setManageTarget(null);
                confirmDeactivate(target);
              }}
              disabled={busy}
            />
          </View>
        ) : null}
      </Sheet>
    </View>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: colors.canvas,
  },
  controls: {
    gap: space.md,
    marginBottom: space.lg,
  },
  fieldBlock: {
    marginBottom: space.lg,
  },
  productLead: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.md,
  },
  productLeadCopy: {
    flex: 1,
    gap: 2,
  },
  imagePreviewRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.md,
  },
  uploaderCard: {
    marginBottom: space.lg,
    padding: space.md,
    borderWidth: 1,
    borderStyle: 'dashed',
    borderColor: colors.line,
    borderRadius: radius.md,
    backgroundColor: colors.surfaceMuted,
    gap: space.md,
  },
  reasonList: {
    gap: space.sm,
  },
  reasonOption: {
    minHeight: sizes.touch,
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.md,
    paddingHorizontal: space.md,
    paddingVertical: space.sm,
    borderWidth: 1,
    borderColor: colors.line,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceRaised,
  },
  reasonOptionSelected: {
    borderColor: colors.copper,
    backgroundColor: colors.copperSurface,
  },
  reasonRadio: {
    width: 16,
    height: 16,
    borderRadius: 8,
    borderWidth: 2,
    borderColor: colors.muted,
  },
  reasonRadioSelected: {
    borderColor: colors.copperStrong,
    backgroundColor: colors.copperStrong,
  },
  reasonCopy: {
    flex: 1,
    gap: 1,
  },
  reasonTitle: {
    color: colors.ink,
    fontSize: 14,
    fontWeight: '700',
  },
  reasonTitleSelected: {
    color: colors.copperStrong,
  },
  reasonHint: {
    color: colors.muted,
    fontSize: 12,
    lineHeight: 17,
  },
  manageActions: {
    gap: space.sm,
    paddingBottom: space.sm,
  },
  emptyFilterBlock: {
    alignItems: 'center',
    gap: space.sm,
    paddingBottom: space.md,
  },
  productName: {
    color: colors.ink,
    fontSize: 16,
    fontWeight: '700',
  },
  rowTitle: {
    color: colors.ink,
    fontSize: 15,
    fontWeight: '700',
  },
  rowMeta: {
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
  stockValue: {
    alignItems: 'flex-end',
  },
  stockNumber: {
    color: colors.copperStrong,
    fontSize: 24,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  stockCaption: {
    color: colors.muted,
    fontSize: 10,
    textTransform: 'uppercase',
    letterSpacing: 0.8,
  },
  panelFootText: {
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
  sheetNote: {
    marginBottom: space.lg,
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
});
