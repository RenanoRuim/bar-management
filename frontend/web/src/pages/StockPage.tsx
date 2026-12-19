import {
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ChangeEvent,
  type FormEvent,
} from 'react'
import {
  changeProductStock,
  createSectorProduct,
  deactivateSectorProduct,
  getSectorProducts,
  productTypes,
  removeProductImage,
  stockExitReasons,
  updateSectorProduct,
  uploadProductImage,
  type Product,
  type ProductDetails,
  type ProductType,
  type StockExitReason,
  type StockSector,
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
  ProductFilterBar,
  ProductThumb,
  type DataTableColumn,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { useAuth } from '../context/AuthContext'
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import { formatBRL, formatInteger } from '../lib/format'
import {
  LOW_STOCK_THRESHOLD,
  filterProducts,
  isSafeDisplayImageUrl,
  type ProductCategoryFilter,
  type ProductStockFilter,
} from '../lib/productFilter'

type StockDialog =
  | { kind: 'create' }
  | { kind: 'edit'; product: Product }
  | { kind: 'image'; product: Product }
  | { kind: 'stock'; product: Product; movement: 'entries' | 'withdrawals' }

const MAX_IMAGE_BYTES = 2 * 1024 * 1024
const ALLOWED_IMAGE_TYPES = new Set([
  'image/jpeg',
  'image/png',
  'image/webp',
])

const REASON_LABELS: Record<StockExitReason, string> = {
  Venda: 'Venda',
  ConsumoInterno: 'Consumo interno',
  Perda: 'Perda',
}

const emptyDetails = (sector: StockSector): ProductDetails => ({
  name: '',
  salePrice: sector === 'Bar' ? 0 : null,
  type: sector === 'Bar' ? 'Bebidas' : null,
  imageUrl: '',
})

export default function StockPage() {
  const { isAdmin } = useAuth()
  const [sector, setSector] = useState<StockSector>('Bar')
  const loadProducts = useCallback(
    () => getSectorProducts(sector),
    [sector],
  )
  const resource = useApiResource<Product[]>(loadProducts, [])

  const [searchQuery, setSearchQuery] = useState('')
  const [categoryFilter, setCategoryFilter] =
    useState<ProductCategoryFilter>('Todas')
  const [stockFilter, setStockFilter] = useState<ProductStockFilter>('all')

  const [dialog, setDialog] = useState<StockDialog | null>(null)
  const [details, setDetails] = useState<ProductDetails>(emptyDetails('Bar'))
  const [imageFile, setImageFile] = useState<File | null>(null)
  const [showImageUrlField, setShowImageUrlField] = useState(false)
  const [initialQuantity, setInitialQuantity] = useState('0')
  const [stockQuantity, setStockQuantity] = useState('')
  const [stockReason, setStockReason] = useState<StockExitReason>('Perda')
  const [busy, setBusy] = useState(false)
  const [dialogError, setDialogError] = useState('')
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const [productToDeactivate, setProductToDeactivate] =
    useState<Product | null>(null)

  const imagePreviewUrl = useMemo(
    () => (imageFile ? URL.createObjectURL(imageFile) : null),
    [imageFile],
  )

  useEffect(() => {
    return () => {
      if (imagePreviewUrl) URL.revokeObjectURL(imagePreviewUrl)
    }
  }, [imagePreviewUrl])

  const filteredProducts = useMemo(
    () =>
      filterProducts(resource.data, {
        query: searchQuery,
        category: sector === 'Bar' ? categoryFilter : 'Todas',
        stockFilter,
      }),
    [resource.data, searchQuery, sector, categoryFilter, stockFilter],
  )

  function resetFilters() {
    setSearchQuery('')
    setCategoryFilter('Todas')
    setStockFilter('all')
  }

  function switchSector(next: StockSector) {
    if (next === sector) return
    setActionError('')
    setNotice('')
    resetFilters()
    setSector(next)
  }

  function openCreate() {
    setDetails(emptyDetails(sector))
    setImageFile(null)
    setShowImageUrlField(false)
    setInitialQuantity('0')
    setDialogError('')
    setDialog({ kind: 'create' })
  }

  function openEdit(product: Product) {
    const existingUrl = product.imageUrl ?? ''
    setDetails({
      name: product.name,
      salePrice: product.salePrice,
      type: product.type,
      imageUrl: existingUrl,
    })
    setImageFile(null)
    setShowImageUrlField(/^https?:\/\//i.test(existingUrl))
    setDialogError('')
    setDialog({ kind: 'edit', product })
  }

  function openImageDialog(product: Product) {
    const existingUrl = product.imageUrl ?? ''
    setDetails({
      name: product.name,
      salePrice: product.salePrice,
      type: product.type,
      imageUrl: existingUrl,
    })
    setImageFile(null)
    setShowImageUrlField(/^https?:\/\//i.test(existingUrl))
    setDialogError('')
    setDialog({ kind: 'image', product })
  }

  function openStock(product: Product, movement: 'entries' | 'withdrawals') {
    setStockQuantity('')
    setStockReason('Perda')
    setDialogError('')
    setDialog({ kind: 'stock', product, movement })
  }

  function closeDialog() {
    if (busy) return
    setDialog(null)
    setImageFile(null)
    setDialogError('')
  }

  function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const selected = event.target.files?.[0] ?? null
    if (!selected) {
      setImageFile(null)
      return
    }

    if (!ALLOWED_IMAGE_TYPES.has(selected.type)) {
      setDialogError('Formato inválido. Envie uma imagem JPEG, PNG ou WebP.')
      event.target.value = ''
      return
    }

    if (selected.size > MAX_IMAGE_BYTES) {
      setDialogError('A imagem deve ter no máximo 2 MB.')
      event.target.value = ''
      return
    }

    setDialogError('')
    setImageFile(selected)
  }

  function clearDialogImage() {
    setImageFile(null)
    setDetails((prev) => ({ ...prev, imageUrl: '' }))
  }

  async function submitDialog(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!dialog) return

    const trimmedImageUrl = details.imageUrl?.trim() ?? ''

    if (dialog.kind === 'stock') {
      const quantity = Number(stockQuantity)
      if (!Number.isInteger(quantity) || quantity <= 0) {
        setDialogError('Informe uma quantidade inteira maior que zero.')
        return
      }
    } else if (dialog.kind === 'image') {
      if (!imageFile && trimmedImageUrl && !isSafeDisplayImageUrl(trimmedImageUrl)) {
        setDialogError(
          'Informe uma URL de imagem http(s) válida ou selecione um arquivo JPEG, PNG ou WebP.',
        )
        return
      }
    } else {
      if (!details.name.trim()) {
        setDialogError('Informe o nome do produto.')
        return
      }
      if (
        sector === 'Bar' &&
        (details.salePrice === null ||
          !Number.isFinite(details.salePrice) ||
          details.salePrice < 0)
      ) {
        setDialogError('Informe um preço de venda válido.')
        return
      }
      if (sector === 'Bar' && !details.type) {
        setDialogError('Escolha o tipo do produto.')
        return
      }
      if (!imageFile && trimmedImageUrl && !isSafeDisplayImageUrl(trimmedImageUrl)) {
        setDialogError(
          'Informe uma URL de imagem http(s) válida ou envie um arquivo JPEG, PNG ou WebP.',
        )
        return
      }
      if (dialog.kind === 'create') {
        const quantity = Number(initialQuantity)
        if (!Number.isInteger(quantity) || quantity < 0) {
          setDialogError(
            'Informe uma quantidade inicial inteira igual ou maior que zero.',
          )
          return
        }
      }
    }

    setBusy(true)
    setDialogError('')
    setActionError('')
    setNotice('')
    try {
      if (dialog.kind === 'create') {
        const created = await createSectorProduct(sector, {
          name: details.name.trim(),
          salePrice: sector === 'Bar' ? Number(details.salePrice) : null,
          type: sector === 'Bar' ? details.type : null,
          quantity: Number(initialQuantity),
          imageUrl: !imageFile && trimmedImageUrl ? trimmedImageUrl : null,
        })
        if (imageFile) {
          await uploadProductImage(sector, created.id, imageFile)
        }
        setNotice('Produto cadastrado.')
      } else if (dialog.kind === 'image') {
        if (imageFile) {
          await uploadProductImage(sector, dialog.product.id, imageFile)
          setNotice(`Foto de ${dialog.product.name} atualizada.`)
        } else if (!trimmedImageUrl) {
          await removeProductImage(sector, dialog.product.id)
          setNotice(`Foto de ${dialog.product.name} removida.`)
        } else {
          await updateSectorProduct(sector, dialog.product.id, {
            name: dialog.product.name,
            salePrice: sector === 'Bar' ? dialog.product.salePrice : null,
            type: sector === 'Bar' ? dialog.product.type : null,
            imageUrl: trimmedImageUrl,
          })
          setNotice(`Foto de ${dialog.product.name} atualizada.`)
        }
      } else if (dialog.kind === 'edit') {
        const hadLocalUpload = Boolean(
          dialog.product.imageUrl?.startsWith('/uploads/products/'),
        )
        if (!imageFile && !trimmedImageUrl && hadLocalUpload) {
          await removeProductImage(sector, dialog.product.id)
        }
        await updateSectorProduct(sector, dialog.product.id, {
          name: details.name.trim(),
          salePrice: sector === 'Bar' ? Number(details.salePrice) : null,
          type: sector === 'Bar' ? details.type : null,
          imageUrl: imageFile
            ? (dialog.product.imageUrl ?? null)
            : trimmedImageUrl || null,
        })
        if (imageFile) {
          await uploadProductImage(sector, dialog.product.id, imageFile)
        }
        setNotice('Produto atualizado. O saldo não foi alterado.')
      } else {
        await changeProductStock(
          sector,
          dialog.product.id,
          dialog.movement,
          Number(stockQuantity),
          dialog.movement === 'withdrawals' ? stockReason : undefined,
        )
        setNotice(
          dialog.movement === 'entries'
            ? 'Entrada registrada.'
            : 'Retirada registrada.',
        )
      }

      setDialog(null)
      setImageFile(null)
      await resource.reload()
    } catch (cause) {
      setDialogError(
        errorMessage(cause, 'Não foi possível salvar a alteração.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function confirmDeactivate() {
    if (!productToDeactivate) return
    const target = productToDeactivate
    setBusy(true)
    setActionError('')
    setNotice('')
    try {
      await deactivateSectorProduct(sector, target.id)
      setNotice(`Produto ${target.name} inativado.`)
      setProductToDeactivate(null)
      await resource.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível inativar o produto.'),
      )
    } finally {
      setBusy(false)
    }
  }

  function renderImageUploadSection() {
    const hasImage = Boolean(imageFile || details.imageUrl?.trim())
    return (
      <div className="uploader-card">
        <div className="uploader-main">
          <div className="uploader-preview-group">
            {imagePreviewUrl ? (
              <span className="product-thumb size-lg" aria-hidden="true">
                <img src={imagePreviewUrl} alt="" />
              </span>
            ) : (
              <ProductThumb
                name={details.name || 'Produto'}
                imageUrl={details.imageUrl}
                type={sector === 'Bar' ? details.type : null}
                sector={sector}
                size="lg"
              />
            )}
            <div className="product-cell-copy">
              <span className="cell-title">Foto do produto</span>
              <span className="cell-meta">
                {imageFile
                  ? imageFile.name
                  : details.imageUrl?.trim()
                    ? 'Imagem ativa na listagem e nos pedidos'
                    : 'Opcional · JPG, PNG ou WebP até 2 MB'}
              </span>
            </div>
          </div>

          <div className="uploader-controls">
            <label
              htmlFor="produto-imagem-arquivo"
              className="uploader-trigger"
            >
              <Icon name="upload" size={16} />
              <span>{hasImage ? 'Trocar foto' : 'Escolher foto'}</span>
              <input
                id="produto-imagem-arquivo"
                className="sr-only"
                type="file"
                accept="image/jpeg,image/png,image/webp"
                onChange={handleFileChange}
                disabled={busy}
              />
            </label>
            {hasImage && (
              <Button
                variant="ghost"
                size="small"
                onClick={clearDialogImage}
                disabled={busy}
              >
                Remover
              </Button>
            )}
          </div>
        </div>

        {!imageFile && (
          <>
            {!showImageUrlField ? (
              <button
                type="button"
                className="uploader-link-toggle"
                onClick={() => setShowImageUrlField(true)}
                disabled={busy}
              >
                Usar link externo
              </button>
            ) : (
              <FormField
                id="produto-imagem-url"
                label="Link da imagem (opcional)"
              >
                <input
                  type="url"
                  value={details.imageUrl ?? ''}
                  onChange={(event) =>
                    setDetails({ ...details, imageUrl: event.target.value })
                  }
                  placeholder="https://exemplo.com/foto.webp"
                  maxLength={500}
                  disabled={busy}
                />
              </FormField>
            )}
          </>
        )}
      </div>
    )
  }

  const columns: DataTableColumn<Product>[] = [
    {
      key: 'name',
      header: 'Produto',
      cell: (product) => (
        <div className="product-cell">
          {isAdmin ? (
            <button
              type="button"
              className="product-thumb-btn"
              onClick={() => openImageDialog(product)}
              disabled={busy}
              title={`Clique para definir ou alterar a foto de ${product.name}`}
              aria-label={`Definir ou alterar foto de ${product.name}`}
            >
              <ProductThumb
                name={product.name}
                imageUrl={product.imageUrl}
                type={product.type}
                sector={product.sector}
              />
            </button>
          ) : (
            <ProductThumb
              name={product.name}
              imageUrl={product.imageUrl}
              type={product.type}
              sector={product.sector}
            />
          )}
          <div className="product-cell-copy">
            <span className="cell-title">{product.name}</span>
            <span className="cell-meta">
              {product.type ?? (sector === 'Bar' ? 'Sem categoria' : 'Insumo')}
            </span>
          </div>
        </div>
      ),
    },
    {
      key: 'quantity',
      header: 'Saldo',
      align: 'right',
      cell: (product) => (
        <span className="stock-balance-cell">
          {product.quantity <= 0 ? (
            <Badge kind="indisponivel">Sem saldo</Badge>
          ) : product.quantity <= LOW_STOCK_THRESHOLD ? (
            <Badge kind="pending">Baixo</Badge>
          ) : null}
          <span>{formatInteger(product.quantity)}</span>
        </span>
      ),
    },
    ...(sector === 'Bar'
      ? [
          {
            key: 'salePrice',
            header: 'Preço de venda',
            align: 'right' as const,
            cell: (product: Product) => formatBRL(product.salePrice),
          },
        ]
      : []),
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (product) => (
        <div className="row-actions">
          {isAdmin && (
            <Button
              variant="ghost"
              size="small"
              onClick={() => openStock(product, 'entries')}
              disabled={busy}
            >
              + Entrada
            </Button>
          )}
          <Button
            variant="ghost"
            size="small"
            onClick={() => openStock(product, 'withdrawals')}
            disabled={busy}
          >
            − Retirada
          </Button>
          {isAdmin && (
            <ActionMenu
              label={`Mais ações para ${product.name}`}
              disabled={busy}
              items={[
                {
                  key: 'edit',
                  label: 'Editar cadastro',
                  onSelect: () => openEdit(product),
                },
                {
                  key: 'image',
                  label: product.imageUrl ? 'Alterar foto' : 'Adicionar foto',
                  onSelect: () => openImageDialog(product),
                },
                {
                  key: 'deactivate',
                  label: 'Inativar produto',
                  onSelect: () => setProductToDeactivate(product),
                },
              ]}
            />
          )}
        </div>
      ),
    },
  ]

  const dialogTitle =
    dialog?.kind === 'create'
      ? 'Novo produto'
      : dialog?.kind === 'edit'
        ? 'Editar produto'
        : dialog?.kind === 'image'
          ? `Foto · ${dialog.product.name}`
          : dialog?.kind === 'stock'
            ? dialog.movement === 'entries'
              ? 'Registrar entrada'
              : 'Registrar retirada'
            : ''

  return (
    <div>
      <PageHeader
        eyebrow="Estoque"
        title={`Estoque · ${sector}`}
        intro="Pesquise por nome, filtre categorias ou estoque baixo, adicione fotos aos produtos e registre movimentações."
        actions={
          <>
            <div className="segmented" role="group" aria-label="Setor do estoque">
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
              aria-label="Atualizar estoque"
              title="Atualizar estoque"
              onClick={() => void resource.reload()}
              disabled={resource.loading || busy}
            >
              <Icon name="refresh" />
            </Button>
            {isAdmin && (
              <Button
                variant="forest"
                onClick={openCreate}
                disabled={busy}
              >
                Novo produto
              </Button>
            )}
          </>
        }
      />

      {actionError && <Alert kind="error">{actionError}</Alert>}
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

      <Card>
        <div className="panel-head">
          <div>
            <p className="panel-kicker">Produtos ativos</p>
            <h2 className="panel-title">{sector}</h2>
          </div>
          <Badge>
            {resource.loading ? '—' : formatInteger(resource.data.length)}
          </Badge>
        </div>

        {!resource.loading && resource.data.length > 0 && (
          <ProductFilterBar
            idPrefix={`stock-${sector.toLowerCase()}`}
            query={searchQuery}
            onQueryChange={setSearchQuery}
            placeholder={
              sector === 'Bar'
                ? 'Buscar produto por nome…'
                : 'Buscar insumo da Cozinha…'
            }
            showCategories={sector === 'Bar'}
            category={categoryFilter}
            onCategoryChange={setCategoryFilter}
            showStockFilter
            stockFilter={stockFilter}
            onStockFilterChange={setStockFilter}
            totalCount={resource.data.length}
            filteredCount={filteredProducts.length}
          />
        )}

        <div className="panel-body tight">
          {resource.loading ? (
            <LoadingState />
          ) : resource.data.length === 0 ? (
            <EmptyState
              title="Nenhum produto cadastrado"
              description={
                isAdmin
                  ? 'Use “Novo produto” acima para cadastrar um item (já é possível enviar a foto no cadastro).'
                  : 'Solicite ao Admin que cadastre os produtos deste setor.'
              }
            />
          ) : filteredProducts.length === 0 ? (
            <EmptyState
              title="Nenhum produto encontrado"
              description="Nenhum item corresponde à busca ou aos filtros selecionados."
              action={
                <Button variant="ghost" size="small" onClick={resetFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <DataTable
              columns={columns}
              rows={filteredProducts}
              rowKey={(product) => product.id}
              caption={`Produtos ativos do setor ${sector}`}
            />
          )}
        </div>
      </Card>

      {dialog && (
        <Dialog open title={dialogTitle} onClose={closeDialog}>
          <form onSubmit={submitDialog}>
            {dialog.kind === 'stock' ? (
              <>
                <div className="dialog-context">
                  <div className="product-cell">
                    <ProductThumb
                      name={dialog.product.name}
                      imageUrl={dialog.product.imageUrl}
                      type={dialog.product.type}
                      sector={dialog.product.sector}
                    />
                    <div className="product-cell-copy">
                      <span className="cell-title">{dialog.product.name}</span>
                      <span className="cell-meta">
                        Saldo atual: {formatInteger(dialog.product.quantity)}
                      </span>
                    </div>
                  </div>
                </div>
                <FormField
                  id="estoque-quantidade"
                  label="Quantidade"
                  hint={
                    dialog.movement === 'entries'
                      ? 'A entrada soma ao saldo atual.'
                      : 'A retirada subtrai do saldo atual.'
                  }
                >
                  <input
                    type="number"
                    min="1"
                    step="1"
                    inputMode="numeric"
                    value={stockQuantity}
                    onChange={(event) => setStockQuantity(event.target.value)}
                    placeholder="Ex.: 1"
                    required
                  />
                </FormField>
                {dialog.movement === 'withdrawals' && (
                  <fieldset className="choice-group">
                    <legend>Motivo da saída</legend>
                    <div className="choice-list">
                      {stockExitReasons.map((reason) => (
                        <button
                          key={reason}
                          type="button"
                          className="choice"
                          aria-pressed={stockReason === reason}
                          onClick={() => setStockReason(reason)}
                        >
                          {REASON_LABELS[reason]}
                        </button>
                      ))}
                    </div>
                  </fieldset>
                )}
              </>
            ) : dialog.kind === 'image' ? (
              renderImageUploadSection()
            ) : (
              <>
                <FormField id="produto-nome" label="Nome">
                  <input
                    type="text"
                    value={details.name}
                    onChange={(event) =>
                      setDetails({ ...details, name: event.target.value })
                    }
                    placeholder="Ex.: Coca-Cola Lata 350ml"
                    autoCapitalize="words"
                    maxLength={120}
                    required
                  />
                </FormField>

                {renderImageUploadSection()}

                {sector === 'Bar' ? (
                  <>
                    <FormField id="produto-preco" label="Preço de venda">
                      <input
                        type="number"
                        min="0"
                        step="0.01"
                        inputMode="decimal"
                        value={details.salePrice ?? ''}
                        onChange={(event) =>
                          setDetails({
                            ...details,
                            salePrice:
                              event.target.value === ''
                                ? null
                                : Number(event.target.value),
                          })
                        }
                        placeholder="Ex.: 12,50"
                        required
                      />
                    </FormField>
                    <fieldset className="choice-group">
                      <legend>Tipo</legend>
                      <div className="choice-list">
                        {productTypes.map((type: ProductType) => (
                          <button
                            key={type}
                            type="button"
                            className="choice"
                            aria-pressed={details.type === type}
                            onClick={() =>
                              setDetails({ ...details, type })
                            }
                          >
                            {type}
                          </button>
                        ))}
                      </div>
                    </fieldset>
                  </>
                ) : (
                  <p className="field-hint">
                    Itens da Cozinha não exigem preço nem categoria comercial.
                  </p>
                )}

                {dialog.kind === 'create' && (
                  <FormField
                    id="produto-quantidade-inicial"
                    label="Quantidade inicial"
                    hint="Pode começar em zero e receber entradas depois."
                  >
                    <input
                      type="number"
                      min="0"
                      step="1"
                      inputMode="numeric"
                      value={initialQuantity}
                      onChange={(event) =>
                        setInitialQuantity(event.target.value)
                      }
                      placeholder="0"
                      required
                    />
                  </FormField>
                )}
                {dialog.kind === 'edit' && (
                  <p className="field-hint">
                    A quantidade não é alterada pela edição. Registre uma
                    entrada ou retirada para ajustar o saldo.
                  </p>
                )}
              </>
            )}

            {dialogError && (
              <p className="field-error" role="alert">
                {dialogError}
              </p>
            )}

            <div className="dialog-actions">
              <Button variant="ghost" onClick={closeDialog} disabled={busy}>
                Cancelar
              </Button>
              <Button variant="forest" type="submit" disabled={busy}>
                {busy
                  ? 'Salvando…'
                  : dialog.kind === 'stock'
                    ? 'Registrar'
                    : dialog.kind === 'image'
                      ? 'Salvar foto'
                      : 'Salvar'}
              </Button>
            </div>
          </form>
        </Dialog>
      )}

      <ConfirmDialog
        open={Boolean(productToDeactivate)}
        title="Inativar produto"
        description={`Inativar o produto "${productToDeactivate?.name ?? ''}"? Ele deixará de aparecer nesta lista.`}
        confirmLabel="Inativar produto"
        tone="danger"
        busy={busy}
        onConfirm={() => void confirmDeactivate()}
        onClose={() => setProductToDeactivate(null)}
      />
    </div>
  )
}
