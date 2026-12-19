import { useCallback, useEffect, useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import {
  ApiError,
  copyDailyMenu,
  createMenuDish,
  getActiveCatalogCacheFallback,
  getDailyMenu,
  getMenuDishes,
  publishDailyMenu,
  saveDailyMenu,
  setDailyMenuAvailability,
  updateMenuDish,
  type DailyMenu,
  type MenuDish,
} from '@/api/products';
import {
  Badge,
  Banner,
  Button,
  EmptyState,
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
  addDaysToDateInput,
  applyBrDateMask,
  formatBRL,
  formatDateInput,
  formatDateTimeSaoPaulo,
  parseBrDateToIso,
  parseDecimal,
  saoPauloDateInput,
} from '@/ui/format';
import { colors, space } from '@/ui/theme';

type Props = {
  isAdmin: boolean;
};

const initialDate = saoPauloDateInput();

export default function MenuScreen({ isAdmin }: Props) {
  const [menuDishes, setMenuDishes] = useState<MenuDish[]>([]);
  const [dailyMenu, setDailyMenu] = useState<DailyMenu | null>(null);
  const [menuDate, setMenuDate] = useState(initialDate);
  const [dateDraft, setDateDraft] = useState(() => formatDateInput(initialDate));
  const [dateError, setDateError] = useState('');
  const [menuLoading, setMenuLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [staleCacheAt, setStaleCacheAt] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [newDishName, setNewDishName] = useState('');
  const [newDishPrice, setNewDishPrice] = useState('');
  const [editingDishId, setEditingDishId] = useState<string | null>(null);
  const [copyOpen, setCopyOpen] = useState(false);
  const [copyDate, setCopyDate] = useState('');
  const [copyError, setCopyError] = useState('');

  const loadDailyMenu = useCallback(async (date: string): Promise<void> => {
    setMenuLoading(true);
    setError('');
    try {
      const [menuResult, dishesResult] = await Promise.allSettled([
        getDailyMenu(date),
        getMenuDishes(),
      ]);

      if (dishesResult.status === 'fulfilled') {
        setMenuDishes(dishesResult.value);
        setStaleCacheAt(getActiveCatalogCacheFallback().dish);
      } else {
        setMenuDishes([]);
        setStaleCacheAt(null);
      }

      if (menuResult.status === 'fulfilled') {
        setDailyMenu(menuResult.value);
      } else {
        const loadError = menuResult.reason;
        setDailyMenu(null);
        if (!(loadError instanceof ApiError && loadError.status === 404)) {
          setError(
            loadError instanceof Error
              ? loadError.message
              : 'Não foi possível carregar o cardápio.',
          );
        }
      }
    } finally {
      setMenuLoading(false);
    }
  }, []);

  useEffect(() => {
    async function load() {
      await loadDailyMenu(menuDate);
    }
    void load();
  }, [menuDate, loadDailyMenu]);

  function applyDate() {
    const parsedIso = parseBrDateToIso(dateDraft);
    if (!parsedIso) {
      setDateError('Informe uma data válida (ex.: 16/12/2026).');
      return;
    }
    setDateError('');
    if (parsedIso === menuDate) {
      void loadDailyMenu(menuDate);
      return;
    }
    setMenuDate(parsedIso);
  }

  function stepDate(deltaDays: number) {
    const nextIso = addDaysToDateInput(menuDate, deltaDays);
    setMenuDate(nextIso);
    setDateDraft(formatDateInput(nextIso));
    setDateError('');
  }

  async function handleSaveDailyMenu() {
    if (menuDishes.length === 0) {
      setError('Cadastre ao menos um prato antes de salvar o cardápio.');
      return;
    }
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const items = menuDishes.map((dish, index) => {
        const existing = dailyMenu?.items.find((item) => item.dishId === dish.id);
        return {
          dishId: dish.id,
          displayOrder: existing?.displayOrder ?? index,
          isAvailable: existing?.isAvailable ?? true,
          price: existing?.price ?? dish.salePrice,
        };
      });
      await saveDailyMenu(menuDate, items);
      setNotice('Cardápio salvo como rascunho.');
      await loadDailyMenu(menuDate);
    } catch (saveError) {
      setError(
        saveError instanceof Error
          ? saveError.message
          : 'Não foi possível salvar o cardápio.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function handlePublishDailyMenu() {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      await publishDailyMenu(menuDate);
      setNotice('Cardápio publicado para a data selecionada.');
      await loadDailyMenu(menuDate);
    } catch (publishError) {
      setError(
        publishError instanceof Error
          ? publishError.message
          : 'Não foi possível publicar o cardápio.',
      );
    } finally {
      setBusy(false);
    }
  }

  function openCopy() {
    const tomorrow = addDaysToDateInput(menuDate, 1);
    setCopyDate(formatDateInput(tomorrow));
    setCopyError('');
    setCopyOpen(true);
  }

  async function handleCopyDailyMenu() {
    const targetIso = parseBrDateToIso(copyDate);
    if (!targetIso) {
      setCopyError('Informe uma data válida (ex.: 17/12/2026).');
      return;
    }
    if (targetIso === menuDate) {
      setCopyError('Escolha uma data diferente da origem.');
      return;
    }
    setBusy(true);
    setCopyError('');
    setError('');
    setNotice('');
    try {
      await copyDailyMenu(menuDate, targetIso);
      setCopyOpen(false);
      setMenuDate(targetIso);
      setDateDraft(formatDateInput(targetIso));
      setNotice(`Cardápio copiado como rascunho para ${formatDateInput(targetIso)}.`);
    } catch (copyFailure) {
      setCopyError(
        copyFailure instanceof Error
          ? copyFailure.message
          : 'Não foi possível copiar o cardápio.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function handleDailyAvailability(dishId: string, isAvailable: boolean) {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const updated = await setDailyMenuAvailability(menuDate, dishId, isAvailable);
      setDailyMenu(updated);
      setNotice(
        isAvailable
          ? 'Prato disponível no cardápio.'
          : 'Prato marcado como indisponível.',
      );
    } catch (availabilityError) {
      setError(
        availabilityError instanceof Error
          ? availabilityError.message
          : 'Não foi possível alterar a disponibilidade.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function saveMenuDish() {
    const name = newDishName.trim();
    const price = parseDecimal(newDishPrice);
    if (!name || !Number.isFinite(price) || price <= 0) {
      setError('Informe nome e preço maior que zero para o prato.');
      return;
    }
    setBusy(true);
    setError('');
    setNotice('');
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
      setMenuDishes(await getMenuDishes());
      setNotice(
        wasEditing
          ? 'Prato atualizado no catálogo.'
          : 'Prato cadastrado no catálogo.',
      );
    } catch (createError) {
      setError(
        createError instanceof Error
          ? createError.message
          : 'Não foi possível salvar o prato.',
      );
    } finally {
      setBusy(false);
    }
  }

  const draftEditable = !dailyMenu || dailyMenu.status === 'Rascunho';
  const sortedItems = dailyMenu
    ? dailyMenu.items.slice().sort((a, b) => a.displayOrder - b.displayOrder)
    : [];

  return (
    <View style={styles.screen}>
      <ScreenScroll
        refreshing={refreshing}
        onRefresh={() => {
          setRefreshing(true);
          void loadDailyMenu(menuDate).finally(() => setRefreshing(false));
        }}
      >
        <ScreenHeader
          eyebrow="Serviço"
          title="Cardápio diário"
          intro={
            isAdmin
              ? 'Monte o serviço do dia a partir do catálogo, marque o que esgotou e publique a versão final.'
              : 'Veja o que está disponível no serviço do dia.'
          }
          topRight={
            <IconButton
              icon="refresh"
              accessibilityLabel="Atualizar cardápio"
              onPress={() => void loadDailyMenu(menuDate)}
              disabled={menuLoading || busy}
            />
          }
        />

        {staleCacheAt ? (
          <Banner kind="warning">
            Catálogo carregado do cache local (salvo em{' '}
            {formatDateTimeSaoPaulo(staleCacheAt)}) — dados possivelmente
            desatualizados.
          </Banner>
        ) : null}
        {error ? <Banner kind="error">{error}</Banner> : null}
        {notice ? <Banner kind="success">{notice}</Banner> : null}

        <Panel
          kicker="Data selecionada"
          title={formatDateInput(menuDate)}
          action={
            <Badge tone={dailyMenu?.status === 'Publicado' ? 'success' : 'copper'}>
              {dailyMenu?.status ?? 'Sem cardápio'}
            </Badge>
          }
        >
          <View style={styles.inlineActions}>
            <Button
              label="Dia anterior"
              onPress={() => stepDate(-1)}
              disabled={busy}
            />
            <Button
              label="Hoje"
              variant="secondary"
              onPress={() => {
                const today = saoPauloDateInput();
                setDateDraft(formatDateInput(today));
                setMenuDate(today);
                setDateError('');
              }}
              disabled={busy}
            />
            <Button
              label="Próximo dia"
              onPress={() => stepDate(1)}
              disabled={busy}
            />
          </View>

          <TextField
            label="Ir para data (dd/mm/aaaa)"
            value={dateDraft}
            onChangeText={(value) => {
              setDateDraft(applyBrDateMask(value));
              if (dateError) setDateError('');
            }}
            placeholder="DD/MM/AAAA"
            keyboardType="number-pad"
            maxLength={10}
            error={dateError}
            editable={!busy}
            onSubmitEditing={applyDate}
          />
          <View style={styles.inlineActions}>
            <Button
              label="Consultar data"
              onPress={applyDate}
              disabled={busy}
            />
          </View>
        </Panel>

        <Panel
          kicker={formatDateInput(menuDate)}
          title="Serviço do dia"
          action={<Badge>{sortedItems.length}</Badge>}
          footer={
            isAdmin ? (
              <View style={styles.inlineActions}>
                {draftEditable ? (
                  <>
                    <Button
                      label="Salvar rascunho"
                      variant="primary"
                      onPress={() => void handleSaveDailyMenu()}
                      disabled={busy || menuLoading || menuDishes.length === 0}
                    />
                    <Button
                      label="Publicar"
                      onPress={() => void handlePublishDailyMenu()}
                      disabled={busy || menuLoading}
                    />
                  </>
                ) : null}
                <Button
                  label="Copiar dia"
                  onPress={openCopy}
                  disabled={busy || menuLoading}
                />
              </View>
            ) : null
          }
        >
          {menuLoading ? (
            <LoadingState />
          ) : sortedItems.length === 0 ? (
            <EmptyState
              title="Nenhum item neste cardápio"
              description={
                isAdmin
                  ? 'Salve um rascunho para incluir os pratos do catálogo.'
                  : 'O Admin ainda não publicou o cardápio desta data.'
              }
            />
          ) : (
            sortedItems.map((item, index) => (
              <Row
                key={item.id}
                first={index === 0}
                title={<Text style={styles.itemName}>{item.dishName}</Text>}
                meta={
                  <Text style={styles.rowMeta}>
                    {formatBRL(item.price)} · posição {item.displayOrder}
                  </Text>
                }
                value={
                  <Badge tone={item.isAvailable ? 'success' : 'danger'}>
                    {item.isAvailable ? 'Disponível' : 'Esgotado'}
                  </Badge>
                }
                actions={
                  <Button
                    label={item.isAvailable ? 'Marcar esgotado' : 'Disponibilizar'}
                    variant={item.isAvailable ? 'secondary' : 'primary'}
                    onPress={() =>
                      void handleDailyAvailability(item.dishId, !item.isAvailable)
                    }
                    disabled={busy}
                  />
                }
              />
            ))
          )}
        </Panel>

        {isAdmin ? (
          <Panel
            kicker="Catálogo"
            title={editingDishId ? 'Editar prato' : 'Pratos cadastrados'}
            action={
              <View style={styles.catalogHeaderRight}>
                <Badge>{menuDishes.length}</Badge>
                {editingDishId ? (
                  <Button
                    label="Novo prato"
                    variant="ghost"
                    onPress={() => {
                      setEditingDishId(null);
                      setNewDishName('');
                      setNewDishPrice('');
                    }}
                    disabled={busy}
                  />
                ) : null}
              </View>
            }
          >
            <TextField
              label="Nome do prato"
              value={newDishName}
              onChangeText={setNewDishName}
              placeholder="Ex.: Risoto de cogumelos"
              autoCapitalize="words"
              editable={!busy}
            />
            <TextField
              label="Preço de venda"
              value={newDishPrice}
              onChangeText={setNewDishPrice}
              keyboardType="numeric"
              placeholder="Ex.: 42,90"
              editable={!busy}
            />
            <View style={styles.inlineActions}>
              <Button
                label={editingDishId ? 'Salvar prato' : 'Cadastrar prato'}
                variant="primary"
                onPress={() => void saveMenuDish()}
                disabled={busy || !newDishName.trim() || !newDishPrice.trim()}
              />
              {editingDishId ? (
                <Button
                  label="Cancelar edição"
                  onPress={() => {
                    setEditingDishId(null);
                    setNewDishName('');
                    setNewDishPrice('');
                  }}
                />
              ) : null}
            </View>

            <View style={styles.sectionDivider} />

            {menuDishes.length === 0 ? (
              <EmptyState title="Nenhum prato cadastrado no catálogo" />
            ) : (
              menuDishes.map((dish, index) => (
                <Row
                  key={dish.id}
                  first={index === 0}
                  title={<Text style={styles.itemName}>{dish.name}</Text>}
                  meta={<Text style={styles.rowMeta}>{formatBRL(dish.salePrice)}</Text>}
                  actions={
                    <Button
                      label="Editar"
                      variant="ghost"
                      onPress={() => {
                        setEditingDishId(dish.id);
                        setNewDishName(dish.name);
                        setNewDishPrice(String(dish.salePrice));
                      }}
                      disabled={busy}
                    />
                  }
                />
              ))
            )}
          </Panel>
        ) : null}
      </ScreenScroll>

      <Sheet
        visible={copyOpen}
        title="Copiar cardápio"
        description={`O cardápio de ${formatDateInput(menuDate)} será copiado como rascunho para a data informada.`}
        onClose={() => setCopyOpen(false)}
        busy={busy}
        footer={
          <>
            <Button
              label="Cancelar"
              onPress={() => setCopyOpen(false)}
              disabled={busy}
            />
            <Button
              label="Copiar"
              variant="primary"
              onPress={() => void handleCopyDailyMenu()}
              busy={busy}
            />
          </>
        }
      >
        {copyError ? <Banner kind="error">{copyError}</Banner> : null}
        <TextField
          label="Data de destino (dd/mm/aaaa)"
          value={copyDate}
          onChangeText={(val) => setCopyDate(applyBrDateMask(val))}
          placeholder="DD/MM/AAAA"
          hint="Escolha uma data diferente da atual."
          keyboardType="number-pad"
          maxLength={10}
          autoFocus
          editable={!busy}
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
  inlineActions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
    paddingVertical: space.sm,
  },
  catalogHeaderRight: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.sm,
  },
  sectionDivider: {
    height: 1,
    marginVertical: space.md,
    backgroundColor: colors.lineSoft,
  },
});
