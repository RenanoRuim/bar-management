import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  ApiError,
  changeProductStock,
  compensateStock,
  createSectorProduct,
  deactivateSectorProduct,
  getPendingReviews,
  getPendingSales,
  getRejectedReviews,
  getSectorProducts,
  login,
  productTypes,
  reviewInternalConsumption,
  reviewSale,
  setAccessToken,
  stockExitReasons,
  updateSectorProduct,
  type AuthenticatedUser,
  type InternalConsumptionReview,
  type Product,
  type ProductDetails,
  type ProductType,
  type Sale,
  type StockExitReason,
  type StockSector,
} from './api/products'
import './App.css'

type Dialog =
  | { kind: 'create' }
  | { kind: 'edit'; product: Product }
  | { kind: 'stock'; product: Product; movement: 'entries' | 'withdrawals' }

const emptyDetails = (sector: StockSector): ProductDetails => ({
  name: '',
  salePrice: sector === 'Bar' ? 0 : null,
  type: sector === 'Bar' ? 'Bebidas' : null,
})

function App() {
  const [products, setProducts] = useState<Product[]>([])
  const [reviews, setReviews] = useState<InternalConsumptionReview[]>([])
  const [rejectedReviews, setRejectedReviews] = useState<InternalConsumptionReview[]>([])
  const [pendingSales, setPendingSales] = useState<Sale[]>([])
  const [sector, setSector] = useState<StockSector>('Bar')
  const [user, setUser] = useState<AuthenticatedUser | null>(null)
  const [loginEmail, setLoginEmail] = useState('')
  const [loginPassword, setLoginPassword] = useState('')
  const [loginBusy, setLoginBusy] = useState(false)
  const [loginError, setLoginError] = useState('')
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [details, setDetails] = useState<ProductDetails>(emptyDetails('Bar'))
  const [initialQuantity, setInitialQuantity] = useState('0')
  const [stockQuantity, setStockQuantity] = useState('')
  const [stockReason, setStockReason] = useState<StockExitReason>('Perda')
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const isAdmin = user?.roles.includes('Admin') ?? false

  const loadProducts = useCallback(async () => {
    try {
      const items = await getSectorProducts(sector)
      setProducts(items)
      if (user?.roles.includes('Admin')) {
        const [pending, rejected, sales] = await Promise.all([
          getPendingReviews(sector),
          getRejectedReviews(sector),
          getPendingSales(),
        ])
        setReviews(pending)
        setRejectedReviews(rejected)
        setPendingSales(sales)
      } else {
        setReviews([])
        setRejectedReviews([])
        setPendingSales([])
      }
    } catch (loadError) {
      if (loadError instanceof ApiError && loadError.status === 401) {
        setAccessToken(null)
        setUser(null)
        setDialog(null)
        setLoginError('Sua sessão expirou. Entre novamente.')
        return
      }
      setError(loadError instanceof Error ? loadError.message : 'Não foi possível carregar os produtos.')
    } finally {
      setLoading(false)
    }
  }, [sector, user])

  useEffect(() => {
    if (!user) {
      return
    }

    const currentUser = user
    let cancelled = false
    async function refreshSector() {
      try {
        const items = await getSectorProducts(sector)
        const [pending, rejected, sales] = currentUser.roles.includes('Admin')
          ? await Promise.all([
            getPendingReviews(sector),
            getRejectedReviews(sector),
            getPendingSales(),
          ])
          : [[], [], []]
        if (!cancelled) {
          setProducts(items)
          setReviews(pending)
          setRejectedReviews(rejected)
          setPendingSales(sales)
        }
      } catch (loadError) {
        if (cancelled) return
        if (loadError instanceof ApiError && loadError.status === 401) {
          setAccessToken(null)
          setUser(null)
          setDialog(null)
          setLoginError('Sua sessão expirou. Entre novamente.')
        } else {
          setError(loadError instanceof Error ? loadError.message : 'Não foi possível carregar o estoque.')
        }
      } finally {
        if (!cancelled) setLoading(false)
      }
    }

    void refreshSector()
    return () => {
      cancelled = true
    }
  }, [user, sector])

  async function submitLogin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoginBusy(true)
    setLoginError('')
    try {
      const result = await login(loginEmail.trim(), loginPassword)
      setAccessToken(result.accessToken)
      setLoading(true)
      setUser(result.user)
      setLoginPassword('')
    } catch (error) {
      setLoginError(error instanceof Error ? error.message : 'Não foi possível entrar.')
    } finally {
      setLoginBusy(false)
    }
  }

  function signOut() {
    setAccessToken(null)
    setUser(null)
    setProducts([])
    setReviews([])
    setRejectedReviews([])
    setPendingSales([])
    setLoading(false)
    setDialog(null)
    setLoginPassword('')
    setLoginError('')
  }

  function openCreate() {
    setDetails(emptyDetails(sector))
    setInitialQuantity('0')
    setDialog({ kind: 'create' })
    setError('')
  }

  function openEdit(product: Product) {
    setDetails({ name: product.name, salePrice: product.salePrice, type: product.type })
    setDialog({ kind: 'edit', product })
    setError('')
  }

  function openStock(product: Product, movement: 'entries' | 'withdrawals') {
    setStockQuantity('')
    setStockReason('Perda')
    setDialog({ kind: 'stock', product, movement })
    setError('')
  }

  async function submitDialog(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!dialog) return

    setBusy(true)
    setError('')
    setNotice('')
    try {
      if (dialog.kind === 'create') {
        await createSectorProduct(sector, {
          ...details,
          name: details.name.trim(),
          salePrice: sector === 'Bar' ? Number(details.salePrice) : null,
          type: sector === 'Bar' ? details.type : null,
          quantity: Number(initialQuantity),
        })
        setNotice('Produto cadastrado.')
      } else if (dialog.kind === 'edit') {
        await updateSectorProduct(sector, dialog.product.id, {
          ...details,
          name: details.name.trim(),
          salePrice: sector === 'Bar' ? Number(details.salePrice) : null,
          type: sector === 'Bar' ? details.type : null,
        })
        setNotice('Produto atualizado.')
      } else {
        await changeProductStock(
          sector,
          dialog.product.id,
          dialog.movement,
          Number(stockQuantity),
          dialog.movement === 'withdrawals' ? stockReason : undefined,
        )
        setNotice(dialog.movement === 'entries' ? 'Entrada registrada.' : 'Retirada registrada.')
      }

      setDialog(null)
      await loadProducts()
    } catch (saveError) {
      if (saveError instanceof ApiError && saveError.status === 401) {
        setAccessToken(null)
        setUser(null)
        setDialog(null)
        setProducts([])
        setLoginError('Sua sessão expirou. Entre novamente.')
        return
      }
      setError(saveError instanceof Error ? saveError.message : 'Não foi possível salvar a alteração.')
    } finally {
      setBusy(false)
    }
  }

  async function handleDeactivate(product: Product) {
    if (!window.confirm(`Inativar "${product.name}"? O produto deixará de aparecer na lista.`)) return

    setBusy(true)
    setError('')
    setNotice('')
    try {
      await deactivateSectorProduct(sector, product.id)
      setNotice('Produto inativado.')
      await loadProducts()
    } catch (deactivateError) {
      if (deactivateError instanceof ApiError && deactivateError.status === 401) {
        setAccessToken(null)
        setUser(null)
        setProducts([])
        setLoginError('Sua sessão expirou. Entre novamente.')
        return
      }
      setError(deactivateError instanceof Error ? deactivateError.message : 'Não foi possível inativar o produto.')
    } finally {
      setBusy(false)
    }
  }

  async function handleReview(review: InternalConsumptionReview, approved: boolean) {
    const reason = window.prompt(
      approved ? 'Motivo da aprovação:' : 'Motivo da rejeição:',
      approved ? 'Consumo conferido' : '',
    )?.trim()
    if (!reason) return

    setBusy(true)
    setError('')
    try {
      await reviewInternalConsumption(sector, review.id, approved, reason)
      setNotice(approved ? 'Consumo interno aprovado.' : 'Consumo interno rejeitado; o saldo não foi alterado.')
      await loadProducts()
    } catch (reviewError) {
      setError(reviewError instanceof Error ? reviewError.message : 'Não foi possível revisar o consumo.')
    } finally {
      setBusy(false)
    }
  }

  async function handleCompensation(review: InternalConsumptionReview) {
    const rawDelta = window.prompt('Ajuste de quantidade (positivo para entrada, negativo para retirada):')
    if (rawDelta === null) return
    const delta = Number(rawDelta)
    if (!Number.isInteger(delta) || delta === 0 || delta === -2147483648) {
      setError('Informe um ajuste inteiro diferente de zero dentro do limite suportado.')
      return
    }

    const justification = window.prompt('Justificativa do ajuste compensatório:')?.trim()
    if (!justification) return
    setBusy(true)
    setError('')
    try {
      await compensateStock(sector, review.productId, review.movementId, delta, justification)
      setNotice('Ajuste compensatório registrado no histórico.')
      await loadProducts()
    } catch (compensationError) {
      setError(compensationError instanceof Error
        ? compensationError.message
        : 'Não foi possível registrar o ajuste.')
    } finally {
      setBusy(false)
    }
  }

  async function handleSaleReview(sale: Sale, validated: boolean) {
    const reason = window.prompt(
      validated ? 'Motivo da validação:' : 'Motivo da devolução para correção:',
      validated ? 'Conferido' : '',
    )?.trim()
    if (!reason) return

    setBusy(true)
    setError('')
    setNotice('')
    try {
      await reviewSale(sale.id, validated, reason)
      setNotice(validated
        ? `Fechamento da mesa ${sale.tableName} validado.`
        : `Fechamento devolvido; o pedido da mesa ${sale.tableName} foi reaberto.`)
      await loadProducts()
    } catch (reviewError) {
      if (reviewError instanceof ApiError && reviewError.status === 401) {
        setAccessToken(null)
        setUser(null)
        setLoginError('Sua sessão expirou. Entre novamente.')
        return
      }
      setError(reviewError instanceof Error ? reviewError.message : 'Não foi possível revisar o fechamento.')
    } finally {
      setBusy(false)
    }
  }

  const isEditing = dialog?.kind === 'edit'
  const isCreating = dialog?.kind === 'create'
  const isStockDialog = dialog?.kind === 'stock'
  if (!user) {
    return (
      <main className="page">
        <header className="topbar">
          <a className="brand" href="/" aria-label="Bar Management, início">
            <span className="brand-mark" aria-hidden="true">B</span>
            <span>Bar Management</span>
          </a>
        </header>
        <section className="login-panel">
          <p className="eyebrow">ACESSO AO SISTEMA</p>
          <h1>Entrar</h1>
          <p className="intro">Use sua conta para acessar o estoque.</p>
          <form className="login-form" onSubmit={(event) => void submitLogin(event)}>
            <label>
              E-mail
              <input
                type="email"
                autoComplete="username"
                required
                value={loginEmail}
                onChange={(event) => setLoginEmail(event.target.value)}
              />
            </label>
            <label>
              Senha
              <input
                type="password"
                autoComplete="current-password"
                required
                value={loginPassword}
                onChange={(event) => setLoginPassword(event.target.value)}
              />
            </label>
            {loginError && <p className="alert error" role="alert">{loginError}</p>}
            <button className="button primary" type="submit" disabled={loginBusy}>
              {loginBusy ? 'Entrando…' : 'Entrar'}
            </button>
          </form>
        </section>
      </main>
    )
  }

  return (
    <main className="page">
      <header className="topbar">
        <a className="brand" href="/" aria-label="Bar Management, início">
          <span className="brand-mark" aria-hidden="true">B</span>
          <span>Bar Management</span>
        </a>
        <div className="session-actions">
          <span className="environment">{user.email} · {isAdmin ? 'Admin' : 'Funcionário'}</span>
          <button className="button small secondary" onClick={signOut}>Sair</button>
        </div>
      </header>

      <section className="inventory">
        <div className="page-heading">
          <div>
            <p className="eyebrow">CONTROLE DE ESTOQUE</p>
            <h1>Estoque · {sector}</h1>
            <p className="intro">Saldos e movimentos separados por setor.</p>
          </div>
          <div className="heading-actions">
            <button className={`button ${sector === 'Bar' ? 'primary' : 'secondary'}`} onClick={() => {
              setLoading(true)
              setProducts([])
              setReviews([])
              setRejectedReviews([])
              setSector('Bar')
            }}>
              Bar
            </button>
            <button className={`button ${sector === 'Cozinha' ? 'primary' : 'secondary'}`} onClick={() => {
              setLoading(true)
              setProducts([])
              setReviews([])
              setRejectedReviews([])
              setSector('Cozinha')
            }}>
              Cozinha
            </button>
            <button className="button secondary" onClick={() => {
              setLoading(true)
              setError('')
              void loadProducts()
            }} disabled={loading || busy}>
              Atualizar
            </button>
            {isAdmin && (
              <button className="button primary" onClick={openCreate} disabled={busy}>
                Novo produto
              </button>
            )}
          </div>
        </div>

        {error && !dialog && <p className="alert error" role="alert">{error}</p>}
        {notice && <p className="alert success" role="status">{notice}</p>}

        {isAdmin && (
          <section className="products-panel review-panel" aria-label="Pendências de consumo interno">
            <div className="panel-heading">
              <h2>Consumo interno pendente · {sector}</h2>
              <span>{reviews.length}</span>
            </div>
            {reviews.length === 0 ? (
              <p className="empty-state">Nenhuma revisão pendente.</p>
            ) : reviews.map((review) => (
              <div className="review-row" key={review.id}>
                <span>Produto {review.productId.slice(0, 8)} · saída de {review.quantity} un. · saldo {review.quantityAfter}</span>
                <div className="row-actions">
                  <button className="button small secondary" disabled={busy} onClick={() => void handleReview(review, true)}>
                    Aprovar
                  </button>
                  <button className="button small danger" disabled={busy} onClick={() => void handleReview(review, false)}>
                    Rejeitar
                  </button>
                </div>
              </div>
            ))}
          </section>
        )}

        {isAdmin && rejectedReviews.length > 0 && (
          <section className="products-panel review-panel" aria-label="Consumos internos rejeitados">
            <div className="panel-heading">
              <h2>Consumos rejeitados · {sector}</h2>
              <span>{rejectedReviews.length}</span>
            </div>
            {rejectedReviews.map((review) => (
              <div className="review-row" key={review.id}>
                <span>
                  Produto {review.productId.slice(0, 8)} · saída {review.quantity} un. · {review.reviewReason}
                </span>
                <button
                  className="button small secondary"
                  disabled={busy}
                  onClick={() => void handleCompensation(review)}
                >
                  Ajuste compensatório
                </button>
              </div>
            ))}
          </section>
        )}

        {isAdmin && (
          <section className="products-panel review-panel" aria-label="Fechamentos pendentes">
            <div className="panel-heading">
              <h2>Fechamentos pendentes de validação</h2>
              <span>{pendingSales.length}</span>
            </div>
            {pendingSales.length === 0 ? (
              <p className="empty-state">Nenhum fechamento pendente.</p>
            ) : pendingSales.map((sale) => (
              <article className="review-row" key={sale.id}>
                <div>
                  <strong>Mesa {sale.tableName} · R$ {sale.total.toFixed(2)}</strong>
                  <ul>
                    {sale.items.map((item) => (
                      <li key={item.id}>
                        {item.name} × {item.quantityRemaining} · R$ {item.subtotal.toFixed(2)}
                      </li>
                    ))}
                  </ul>
                  <small>Fechado em {new Date(sale.createdAtUtc).toLocaleString()}</small>
                </div>
                <div className="row-actions">
                  <button
                    className="button small primary"
                    disabled={busy}
                    onClick={() => void handleSaleReview(sale, true)}
                  >
                    Validar
                  </button>
                  <button
                    className="button small danger"
                    disabled={busy}
                    onClick={() => void handleSaleReview(sale, false)}
                  >
                    Devolver para correção
                  </button>
                </div>
              </article>
            ))}
          </section>
        )}

        <section className="products-panel" aria-label="Lista de produtos">
          <div className="panel-heading">
            <h2>Produtos ativos</h2>
            <span>{products.length} {products.length === 1 ? 'produto' : 'produtos'}</span>
          </div>

          {loading ? (
            <p className="empty-state">Carregando produtos…</p>
          ) : products.length === 0 ? (
            <p className="empty-state">Nenhum produto cadastrado. Use “Novo produto” para começar.</p>
          ) : (
            <div className="table-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Produto</th>
                    <th>Categoria</th>
                    <th>Quantidade</th>
                    {sector === 'Bar' && <th>Preço de venda</th>}
                    <th>Ações</th>
                  </tr>
                </thead>
                <tbody>
                  {products.map((product) => (
                    <tr key={product.id}>
                      <td data-label="Produto">
                        <strong>{product.name}</strong>
                        <span className="product-id">{product.id}</span>
                      </td>
                      <td data-label="Categoria">{product.type ?? '—'}</td>
                      <td data-label="Quantidade">{product.quantity}</td>
                      {sector === 'Bar' && (
                        <td data-label="Preço de venda">
                          {product.salePrice === null ? '—' : product.salePrice.toFixed(2)}
                        </td>
                      )}
                      <td data-label="Ações">
                        <div className="row-actions">
                          {isAdmin && (
                            <>
                              <button className="button small secondary" onClick={() => openEdit(product)} disabled={busy}>
                                Editar
                              </button>
                              <button className="button small secondary" onClick={() => openStock(product, 'entries')} disabled={busy}>
                                + Entrada
                              </button>
                            </>
                          )}
                          <button className="button small secondary" onClick={() => openStock(product, 'withdrawals')} disabled={busy}>
                            − Retirada
                          </button>
                          {isAdmin && (
                            <button className="button small danger" onClick={() => void handleDeactivate(product)} disabled={busy}>
                              Inativar
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      </section>

      {dialog && (
        <div className="dialog-backdrop" role="presentation" onMouseDown={(event) => {
          if (event.target === event.currentTarget && !busy) setDialog(null)
        }}>
          <section className="dialog" role="dialog" aria-modal="true" aria-labelledby="dialog-title">
            <div className="dialog-heading">
              <h2 id="dialog-title">
                {isCreating && 'Novo produto'}
                {isEditing && 'Editar produto'}
                {isStockDialog && (dialog.movement === 'entries' ? 'Registrar entrada' : 'Registrar retirada')}
              </h2>
              <button className="icon-button" onClick={() => setDialog(null)} disabled={busy} aria-label="Fechar">
                ×
              </button>
            </div>

            <form onSubmit={(event) => void submitDialog(event)}>
              {isStockDialog ? (
                <>
                  <p className="dialog-description">
                    {dialog.product.name} · saldo atual: {dialog.product.quantity}
                  </p>
                  <label>
                    Quantidade
                    <input
                      autoFocus
                      type="number"
                      min="1"
                      step="1"
                      required
                      value={stockQuantity}
                      onChange={(event) => setStockQuantity(event.target.value)}
                    />
                  </label>
                  {dialog.movement === 'withdrawals' && (
                    <label>
                      Motivo da saída
                      <select
                        value={stockReason}
                        onChange={(event) => setStockReason(event.target.value as StockExitReason)}
                      >
                        {stockExitReasons.map((reason) => <option key={reason} value={reason}>{reason}</option>)}
                      </select>
                    </label>
                  )}
                </>
              ) : (
                <>
                  <label>
                    Nome
                    <input
                      autoFocus
                      type="text"
                      required
                      value={details.name}
                      onChange={(event) => setDetails({ ...details, name: event.target.value })}
                    />
                  </label>
                  {sector === 'Bar' ? (
                    <>
                      <label>
                        Preço de venda
                        <input
                          type="number"
                          min="0.01"
                          step="0.01"
                          required
                          value={details.salePrice ?? ''}
                          onChange={(event) => setDetails({ ...details, salePrice: Number(event.target.value) })}
                        />
                      </label>
                      <label>
                        Tipo
                        <select
                          value={details.type ?? 'Bebidas'}
                          onChange={(event) => setDetails({ ...details, type: event.target.value as ProductType })}
                        >
                          {productTypes.map((type) => <option key={type} value={type}>{type}</option>)}
                        </select>
                      </label>
                    </>
                  ) : (
                    <p className="dialog-description">Itens da cozinha não exigem preço nem categoria comercial.</p>
                  )}
                  {isCreating && (
                    <label>
                      Quantidade inicial
                      <input
                        type="number"
                        min="0"
                        step="1"
                        required
                        value={initialQuantity}
                        onChange={(event) => setInitialQuantity(event.target.value)}
                      />
                    </label>
                  )}
                  {isEditing && (
                    <p className="dialog-description">
                      O saldo atual é {dialog.product.quantity}. Para alterá-lo, registre uma entrada ou retirada.
                    </p>
                  )}
                </>
              )}

              {error && <p className="alert error" role="alert">{error}</p>}
              <div className="dialog-actions">
                <button type="button" className="button secondary" onClick={() => setDialog(null)} disabled={busy}>
                  Cancelar
                </button>
                <button type="submit" className="button primary" disabled={busy}>
                  {busy ? 'Salvando…' : 'Salvar'}
                </button>
              </div>
            </form>
          </section>
        </div>
      )}

      <footer>Bar Management V2 <span aria-hidden="true">·</span> Painel web</footer>
    </main>
  )
}

export default App
