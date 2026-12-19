import { useCallback, useState, type FormEvent } from 'react'
import {
  ApiError,
  copyDailyMenu,
  createMenuDish,
  getDailyMenu,
  getMenuDishes,
  publishDailyMenu,
  saveDailyMenu,
  setDailyMenuAvailability,
  updateMenuDish,
  type DailyMenu,
  type DailyMenuItem,
  type MenuDish,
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
  type DataTableColumn,
} from '../components'
import { PageHeader } from '../components/PageHeader'
import { useAuth } from '../context/AuthContext'
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import {
  addDaysToDateInput,
  formatBRL,
  formatInteger,
  saoPauloDateInput,
} from '../lib/format'

interface MenuData {
  menu: DailyMenu | null
  dishes: MenuDish[]
}

const EMPTY_MENU_DATA: MenuData = { menu: null, dishes: [] }

function formatDateOnly(value: string): string {
  const [year, month, day] = value.split('-')
  return year && month && day ? `${day}/${month}/${year}` : value
}

export default function MenuPage() {
  const { isAdmin } = useAuth()
  const [menuDate, setMenuDate] = useState(saoPauloDateInput())
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const [newDishName, setNewDishName] = useState('')
  const [newDishPrice, setNewDishPrice] = useState('')
  const [editingDishId, setEditingDishId] = useState<string | null>(null)
  const [catalogError, setCatalogError] = useState('')
  const [copyOpen, setCopyOpen] = useState(false)
  const [copyTarget, setCopyTarget] = useState(menuDate)
  const [copyError, setCopyError] = useState('')

  const load = useCallback(async (): Promise<MenuData> => {
    const [menu, dishes] = await Promise.all([
      getDailyMenu(menuDate).catch((loadError) => {
        if (loadError instanceof ApiError && loadError.status === 404) {
          return null
        }
        throw loadError
      }),
      getMenuDishes(),
    ])
    return { menu, dishes }
  }, [menuDate])

  const resource = useApiResource(load, EMPTY_MENU_DATA)
  const menu = resource.data.menu
  const dishes = resource.data.dishes

  function clearFeedback() {
    setActionError('')
    setNotice('')
  }

  async function handleSaveDailyMenu() {
    if (!isAdmin) return
    setBusy(true)
    clearFeedback()
    try {
      const items = dishes.map((dish, index) => {
        const existing = menu?.items.find((item) => item.dishId === dish.id)
        return {
          dishId: dish.id,
          displayOrder: existing?.displayOrder ?? index,
          isAvailable: existing?.isAvailable ?? true,
          price: existing?.price ?? dish.salePrice,
        }
      })
      await saveDailyMenu(menuDate, items)
      setNotice('Cardápio salvo como rascunho.')
      await resource.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível salvar o cardápio.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function handlePublishDailyMenu() {
    if (!isAdmin) return
    setBusy(true)
    clearFeedback()
    try {
      await publishDailyMenu(menuDate)
      setNotice('Cardápio publicado para a data selecionada.')
      await resource.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível publicar o cardápio.'),
      )
    } finally {
      setBusy(false)
    }
  }

  function openCopyDialog() {
    setCopyTarget(menuDate)
    setCopyError('')
    clearFeedback()
    setCopyOpen(true)
  }

  async function confirmCopy(targetDate: string) {
    if (!isAdmin) return
    if (!targetDate) {
      setCopyError('Informe a data de destino.')
      return
    }
    if (targetDate === menuDate) {
      setCopyError('Escolha uma data diferente da atual.')
      return
    }
    setBusy(true)
    setCopyError('')
    clearFeedback()
    try {
      await copyDailyMenu(menuDate, targetDate)
      setCopyOpen(false)
      setMenuDate(targetDate)
      setNotice('Cardápio copiado como rascunho.')
    } catch (cause) {
      setCopyError(
        errorMessage(cause, 'Não foi possível copiar o cardápio.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function handleDailyAvailability(dishId: string, isAvailable: boolean) {
    setBusy(true)
    clearFeedback()
    try {
      await setDailyMenuAvailability(menuDate, dishId, isAvailable)
      setNotice(
        isAvailable
          ? 'Prato disponível no cardápio.'
          : 'Prato marcado como indisponível.',
      )
      await resource.reload()
    } catch (cause) {
      setActionError(
        errorMessage(cause, 'Não foi possível alterar a disponibilidade.'),
      )
    } finally {
      setBusy(false)
    }
  }

  function resetDishForm() {
    setEditingDishId(null)
    setNewDishName('')
    setNewDishPrice('')
    setCatalogError('')
  }

  async function addMenuDish(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const name = newDishName.trim()
    const price = Number(newDishPrice.replace(',', '.'))
    if (!name || !Number.isFinite(price) || price <= 0) {
      setCatalogError('Informe nome e preço válido para o prato.')
      return
    }
    setBusy(true)
    setCatalogError('')
    clearFeedback()
    try {
      if (editingDishId) {
        await updateMenuDish(editingDishId, name, price)
      } else {
        await createMenuDish(name, price)
      }
      setNotice(
        editingDishId
          ? 'Prato atualizado no catálogo.'
          : 'Prato cadastrado no catálogo.',
      )
      resetDishForm()
      await resource.reload()
    } catch (cause) {
      setCatalogError(
        errorMessage(cause, 'Não foi possível cadastrar o prato.'),
      )
    } finally {
      setBusy(false)
    }
  }

  const menuColumns: DataTableColumn<DailyMenuItem>[] = [
    {
      key: 'name',
      header: 'Prato',
      cell: (item) => (
        <>
          <span className="cell-title">{item.dishName}</span>
          <span className="cell-meta">Posição {formatInteger(item.displayOrder)}</span>
        </>
      ),
    },
    {
      key: 'price',
      header: 'Preço do dia',
      align: 'right',
      cell: (item) => formatBRL(item.price),
    },
    {
      key: 'availability',
      header: 'Disponibilidade',
      align: 'right',
      cell: (item) => (
        <div className="row-actions">
          <Badge kind={item.isAvailable ? 'disponivel' : 'indisponivel'}>
            {item.isAvailable ? 'Disponível' : 'Indisponível'}
          </Badge>
          <Button
            variant={item.isAvailable ? 'ghost' : 'forest'}
            size="small"
            onClick={() =>
              void handleDailyAvailability(item.dishId, !item.isAvailable)
            }
            disabled={busy}
          >
            {item.isAvailable ? 'Marcar esgotado' : 'Disponibilizar'}
          </Button>
        </div>
      ),
    },
  ]

  const catalogColumns: DataTableColumn<MenuDish>[] = [
    {
      key: 'name',
      header: 'Prato',
      cell: (dish) => <span className="cell-title">{dish.name}</span>,
    },
    {
      key: 'price',
      header: 'Preço de venda',
      align: 'right',
      cell: (dish) => formatBRL(dish.salePrice),
    },
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (dish) => (
        <Button
          variant="ghost"
          size="small"
          onClick={() => {
            setEditingDishId(dish.id)
            setNewDishName(dish.name)
            setNewDishPrice(String(dish.salePrice))
            setCatalogError('')
          }}
          disabled={busy}
        >
          Editar
        </Button>
      ),
    },
  ]

  const isDraft = menu === null || menu.status === 'Rascunho'

  return (
    <div>
      <PageHeader
        eyebrow="Cardápio"
        title="Cardápio diário"
        intro="Monte o serviço do dia a partir do catálogo, ajuste a disponibilidade e publique a versão final."
        actions={
          <>
            <Button
              variant="ghost"
              iconOnly
              aria-label="Atualizar cardápio"
              title="Atualizar cardápio"
              onClick={() => void resource.reload()}
              disabled={resource.loading || busy}
            >
              <Icon name="refresh" />
            </Button>
            {isAdmin && (
              <>
                {isDraft && (
                  <>
                    <Button
                      variant="ghost"
                      onClick={() => void handleSaveDailyMenu()}
                      disabled={busy || resource.loading || dishes.length === 0}
                    >
                      Salvar rascunho
                    </Button>
                    <Button
                      variant="forest"
                      onClick={() => void handlePublishDailyMenu()}
                      disabled={busy || resource.loading || dishes.length === 0}
                    >
                      Publicar
                    </Button>
                  </>
                )}
                <Button
                  variant="ghost"
                  onClick={openCopyDialog}
                  disabled={busy || resource.loading}
                >
                  Copiar dia
                </Button>
              </>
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

      <div className="page-stack">
        <div className="filter-toolbar">
          <div className="filter-toolbar-fields">
            <div className="field">
              <label htmlFor="cardapio-data">Data do serviço</label>
              <input
                id="cardapio-data"
                className="input"
                type="date"
                value={menuDate}
                onChange={(event) => setMenuDate(event.target.value)}
                disabled={busy}
              />
            </div>
          </div>
          <div className="filter-toolbar-actions">
            <Button
              variant="ghost"
              size="small"
              onClick={() => setMenuDate(addDaysToDateInput(menuDate, -1))}
              disabled={busy}
            >
              Dia anterior
            </Button>
            <Button
              variant="ghost"
              size="small"
              onClick={() => setMenuDate(saoPauloDateInput())}
              disabled={busy}
            >
              Hoje
            </Button>
            <Button
              variant="ghost"
              size="small"
              onClick={() => setMenuDate(addDaysToDateInput(menuDate, 1))}
              disabled={busy}
            >
              Próximo dia
            </Button>
          </div>
        </div>

        <Card>
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Serviço do dia</p>
              <h2 className="panel-title">
                {formatDateOnly(menuDate)}
              </h2>
            </div>
            {menu ? (
              <Badge kind={menu.status === 'Publicado' ? 'disponivel' : 'pending'}>
                {menu.status}
              </Badge>
            ) : (
              <Badge>Sem cardápio</Badge>
            )}
          </div>

          <div className="panel-body tight">
            {resource.loading ? (
              <LoadingState />
            ) : menu === null ? (
              <EmptyState
                title="Nenhum cardápio para esta data"
                description={
                  isAdmin
                    ? 'Salve um rascunho para montar o cardápio com os pratos do catálogo.'
                    : 'O Admin ainda não montou o cardápio desta data.'
                }
                action={
                  isAdmin && dishes.length > 0 ? (
                    <Button
                      variant="forest"
                      onClick={() => void handleSaveDailyMenu()}
                      disabled={busy}
                    >
                      Criar rascunho
                    </Button>
                  ) : undefined
                }
              />
            ) : (
              <DataTable
                columns={menuColumns}
                rows={menu.items}
                rowKey={(item) => item.dishId}
                caption={`Pratos do cardápio de ${formatDateOnly(menuDate)}`}
                empty={
                  <EmptyState
                    title="Cardápio sem pratos"
                    description="Cadastre um prato no catálogo e salve o rascunho para incluí-lo."
                  />
                }
              />
            )}
          </div>

          {menu?.status === 'Publicado' && (
            <div className="panel-foot">
              <span className="field-hint">
                Cardápio publicado. A disponibilidade ainda pode ser alterada.
              </span>
            </div>
          )}
        </Card>

        <Card>
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Catálogo</p>
              <h2 className="panel-title">Pratos cadastrados</h2>
            </div>
            <div className="inline-actions">
              <Badge>{formatInteger(dishes.length)}</Badge>
              {isAdmin && editingDishId && (
                <Button
                  variant="ghost"
                  size="small"
                  onClick={resetDishForm}
                  disabled={busy}
                >
                  Novo prato
                </Button>
              )}
            </div>
          </div>

          {isAdmin && (
            <div className="panel-body">
              <form className="dish-form" onSubmit={addMenuDish}>
                <FormField
                  id="prato-nome"
                  label={editingDishId ? 'Nome do prato (edição)' : 'Nome do prato'}
                >
                  <input
                    type="text"
                    value={newDishName}
                    onChange={(event) => setNewDishName(event.target.value)}
                    placeholder="Nome do prato"
                    maxLength={120}
                    required
                  />
                </FormField>
                <FormField id="prato-preco" label="Preço">
                  <input
                    type="text"
                    inputMode="decimal"
                    value={newDishPrice}
                    onChange={(event) => setNewDishPrice(event.target.value)}
                    placeholder="Ex.: 32,90"
                    required
                  />
                </FormField>
                <div className="dish-form-actions">
                  <Button variant="forest" type="submit" disabled={busy}>
                    {busy
                      ? 'Salvando…'
                      : editingDishId
                        ? 'Salvar prato'
                        : 'Cadastrar prato'}
                  </Button>
                  {editingDishId && (
                    <Button
                      variant="ghost"
                      onClick={resetDishForm}
                      disabled={busy}
                    >
                      Cancelar edição
                    </Button>
                  )}
                </div>
                {catalogError && (
                  <p className="field-error" role="alert">
                    {catalogError}
                  </p>
                )}
              </form>
            </div>
          )}

          <div className="panel-body tight">
            <DataTable
              columns={catalogColumns}
              rows={dishes}
              rowKey={(dish) => dish.id}
              caption="Catálogo de pratos"
              empty={
                <EmptyState
                  title="Nenhum prato cadastrado"
                  description={
                    isAdmin
                      ? 'Cadastre o primeiro prato para montar o cardápio.'
                      : 'Solicite ao Admin que cadastre os pratos.'
                  }
                />
              }
            />
          </div>
        </Card>
      </div>

      {copyOpen && (
        <CopyMenuDialog
          sourceDate={menuDate}
          targetDate={copyTarget}
          busy={busy}
          error={copyError}
          onChange={setCopyTarget}
          onConfirm={() => void confirmCopy(copyTarget)}
          onClose={() => setCopyOpen(false)}
        />
      )}
    </div>
  )
}

function CopyMenuDialog({
  sourceDate,
  targetDate,
  busy,
  error,
  onChange,
  onConfirm,
  onClose,
}: {
  sourceDate: string
  targetDate: string
  busy: boolean
  error: string
  onChange: (value: string) => void
  onConfirm: () => void
  onClose: () => void
}) {
  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    onConfirm()
  }

  return (
    <Dialog
      open
      title="Copiar cardápio"
      onClose={busy ? () => undefined : onClose}
    >
      <p className="dialog-text">
        Copia o cardápio de {formatDateOnly(sourceDate)} como rascunho para a
        data escolhida. O cardápio de destino não é publicado
        automaticamente.
      </p>
      <form onSubmit={handleSubmit}>
        <FormField id="cardapio-destino" label="Data de destino">
          <input
            type="date"
            value={targetDate}
            onChange={(event) => onChange(event.target.value)}
            required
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
            {busy ? 'Copiando…' : 'Copiar cardápio'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
