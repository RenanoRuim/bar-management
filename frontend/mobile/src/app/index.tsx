import { useEffect, useState } from 'react';
import { Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView, useSafeAreaInsets } from 'react-native-safe-area-context';
import {
  ApiError,
  clearAccessToken,
  getCurrentUser,
  getWorkOutboxStatus,
  loadSavedApiBaseUrl,
  readAccessToken,
  reauthenticate,
  setUnauthorizedListener,
  storeAccessToken,
  syncWorkOutbox,
  type AuthenticatedUser,
} from '@/api/products';
import { AUTH_REQUIRED_OUTBOX_ERROR } from '@/offline/outbox';
import LoginScreen from '@/screens/LoginScreen';
import StockScreen from '@/screens/StockScreen';
import OrdersScreen from '@/screens/OrdersScreen';
import MenuScreen from '@/screens/MenuScreen';
import HoursScreen from '@/screens/HoursScreen';
import {
  AppIcon,
  Banner,
  Button,
  Sheet,
  TextField,
  type AppIconName,
} from '@/ui/components';
import { colors, monoFont, radius, sizes, space } from '@/ui/theme';

type Tab = 'stock' | 'orders' | 'menu' | 'hours';

const TABS: {
  key: Tab;
  label: string;
  icon: AppIconName;
  accessibilityLabel: string;
}[] = [
  { key: 'stock', label: 'Estoque', icon: 'stock', accessibilityLabel: 'Estoque' },
  { key: 'orders', label: 'Mesas', icon: 'orders', accessibilityLabel: 'Mesas e pedidos' },
  { key: 'menu', label: 'Cardápio', icon: 'menu', accessibilityLabel: 'Cardápio diário' },
  { key: 'hours', label: 'Ponto', icon: 'hours', accessibilityLabel: 'Registro de horas' },
];

export default function HomeScreen() {
  const [user, setUser] = useState<AuthenticatedUser | null>(null);
  const [authLoading, setAuthLoading] = useState(true);
  const [authError, setAuthError] = useState('');
  const [activeTab, setActiveTab] = useState<Tab>('stock');
  const [sessionExpired, setSessionExpired] = useState(false);
  const [reauthOpen, setReauthOpen] = useState(false);
  const [reauthPassword, setReauthPassword] = useState('');
  const [reauthBusy, setReauthBusy] = useState(false);
  const [reauthError, setReauthError] = useState('');
  const [sessionRevision, setSessionRevision] = useState(0);
  const insets = useSafeAreaInsets();

  const isAdmin = user?.roles.includes('Admin') ?? false;

  useEffect(() => {
    if (!user) {
      setUnauthorizedListener(null);
      return;
    }
    setUnauthorizedListener(() => {
      setSessionExpired(true);
      setReauthError('');
      setReauthOpen(true);
    });
    return () => {
      setUnauthorizedListener(null);
    };
  }, [user]);

  useEffect(() => {
    let cancelled = false;
    void (async () => {
      try {
        await loadSavedApiBaseUrl();
        const token = await readAccessToken();
        if (token) {
          await storeAccessToken(token);
          const currentUser = await getCurrentUser();
          if (!cancelled) {
            setUser(currentUser);
            void syncWorkOutbox(currentUser);
          }
        }
      } catch (loadError) {
        if (loadError instanceof ApiError && loadError.status === 401) {
          await clearAccessToken();
        } else if (!cancelled) {
          setAuthError(
            loadError instanceof Error
              ? loadError.message
              : 'Não foi possível restaurar a sessão.',
          );
        }
      } finally {
        if (!cancelled) setAuthLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  async function handleLogin(currentUser: AuthenticatedUser) {
    setAuthError('');
    setSessionExpired(false);
    setReauthOpen(false);
    setReauthPassword('');
    setReauthError('');
    setUser(currentUser);
    void syncWorkOutbox(currentUser);
  }

  async function submitReauthentication() {
    if (!user) return;
    if (!reauthPassword) {
      setReauthError('Informe sua senha para renovar a sessão.');
      return;
    }
    setReauthBusy(true);
    setReauthError('');
    try {
      const { user: refreshedUser } = await reauthenticate(user, reauthPassword);
      setUser(refreshedUser);
      setSessionExpired(false);
      setReauthPassword('');
      setReauthOpen(false);
      setSessionRevision((prev) => prev + 1);
    } catch (error) {
      setReauthError(
        error instanceof Error
          ? error.message
          : 'Não foi possível renovar a sessão.',
      );
    } finally {
      setReauthBusy(false);
    }
  }

  async function performSignOut() {
    await clearAccessToken();
    setSessionExpired(false);
    setReauthOpen(false);
    setReauthPassword('');
    setReauthError('');
    setUser(null);
    setActiveTab('stock');
  }

  async function signOut() {
    if (user) {
      const items = await getWorkOutboxStatus();
      const ownedPending = items.filter(
        (item) =>
          item.userId === user.id &&
          item.status !== 'sincronizada' &&
          item.status !== 'resolvida',
      );
      if (ownedPending.length > 0) {
        const needsReauth =
          sessionExpired ||
          ownedPending.some(
            (item) => item.lastError === AUTH_REQUIRED_OUTBOX_ERROR,
          );
        Alert.alert(
          'Ações pendentes na fila offline',
          needsReauth
            ? 'Sua sessão expirou com ações pendentes. Reautentique-se para sincronizar agora ou saia mantendo sua fila isolada neste aparelho.'
            : 'Há ações não sincronizadas na fila de jornada. Sincronize na aba Ponto ou saia mantendo sua fila isolada para sincronizar depois.',
          [
            { text: 'Cancelar', style: 'cancel' },
            needsReauth
              ? {
                  text: 'Reautenticar',
                  onPress: () => {
                    setReauthError('');
                    setReauthOpen(true);
                  },
                }
              : {
                  text: 'Ver fila',
                  onPress: () => setActiveTab('hours'),
                },
            {
              text: 'Sair (manter fila)',
              style: 'destructive',
              onPress: () => void performSignOut(),
            },
          ],
        );
        return;
      }
    }
    await performSignOut();
  }

  if (authLoading) {
    return (
      <SafeAreaView style={styles.boot} edges={['top', 'bottom']}>
        <Text style={styles.bootMark}>B</Text>
        <Text style={styles.bootText}>Restaurando sessão…</Text>
      </SafeAreaView>
    );
  }

  if (!user) {
    return <LoginScreen onLogin={handleLogin} initialError={authError} />;
  }

  return (
    <View style={styles.root}>
      <SafeAreaView edges={['top']} style={styles.chrome}>
        <View style={styles.appBar}>
          <View style={styles.identity}>
            <View style={styles.brandMark}>
              <Text style={styles.brandLetter}>B</Text>
            </View>
            <View style={styles.identityText}>
              <Text style={styles.brandName}>Bar Management</Text>
              <Text style={styles.userLine} numberOfLines={1}>
                {user.email}
              </Text>
            </View>
          </View>
          <View style={styles.appBarRight}>
            <View style={styles.roleBadge}>
              <Text style={styles.roleText}>
                {isAdmin ? 'Admin' : 'Funcionário'}
              </Text>
            </View>
            <Pressable
              onPress={() => void signOut()}
              accessibilityRole="button"
              accessibilityLabel="Sair da conta"
              style={({ pressed }) => [
                styles.signOut,
                pressed && styles.signOutPressed,
              ]}
            >
              <Text style={styles.signOutText}>Sair</Text>
            </Pressable>
          </View>
        </View>
        {sessionExpired && (
          <View style={styles.expiredBar}>
            <Text style={styles.expiredText}>
              Sessão expirada. Reautentique-se para sincronizar e continuar.
            </Text>
            <Pressable
              onPress={() => {
                setReauthError('');
                setReauthOpen(true);
              }}
              accessibilityRole="button"
              accessibilityLabel="Reautenticar sessão"
              style={styles.expiredAction}
            >
              <Text style={styles.expiredActionText}>Reautenticar</Text>
            </Pressable>
          </View>
        )}
      </SafeAreaView>

      <View style={styles.content} key={sessionRevision}>
        {activeTab === 'stock' && <StockScreen user={user} isAdmin={isAdmin} />}
        {activeTab === 'orders' && <OrdersScreen user={user} isAdmin={isAdmin} />}
        {activeTab === 'menu' && <MenuScreen isAdmin={isAdmin} />}
        {activeTab === 'hours' && (
          <HoursScreen
            user={user}
            isAdmin={isAdmin}
            onRequestReauth={() => {
              setReauthError('');
              setReauthOpen(true);
            }}
          />
        )}
      </View>

      <View
        style={[
          styles.tabBar,
          { paddingBottom: Math.max(insets.bottom, space.xs) },
        ]}
      >
        {TABS.map((tab) => {
          const active = activeTab === tab.key;
          return (
            <Pressable
              key={tab.key}
              onPress={() => setActiveTab(tab.key)}
              accessibilityRole="tab"
              accessibilityLabel={tab.accessibilityLabel}
              accessibilityState={{ selected: active }}
              style={({ pressed }) => [
                styles.tabButton,
                pressed && styles.tabButtonPressed,
              ]}
            >
              <View style={[styles.tabMark, active && styles.tabMarkActive]} />
              <AppIcon
                name={tab.icon}
                size={18}
                color={active ? colors.copperBright : colors.onChromeMuted}
              />
              <Text style={[styles.tabLabel, active && styles.tabLabelActive]}>
                {tab.label}
              </Text>
            </Pressable>
          );
        })}
      </View>

      <Sheet
        visible={reauthOpen}
        title="Reautenticar sessão"
        description={`O token de ${user.email} expirou. Informe sua senha para renovar a sessão e sincronizar a fila local sem perder nenhum registro.`}
        onClose={() => setReauthOpen(false)}
        busy={reauthBusy}
        footer={
          <View style={styles.sheetActions}>
            <Button
              label="Depois"
              variant="ghost"
              onPress={() => setReauthOpen(false)}
              disabled={reauthBusy}
            />
            <Button
              label="Renovar e sincronizar"
              variant="primary"
              onPress={() => void submitReauthentication()}
              busy={reauthBusy}
              disabled={!reauthPassword}
            />
          </View>
        }
      >
        <View style={styles.sheetBody}>
          <TextField
            label="Conta"
            value={user.email}
            onChangeText={() => {}}
            editable={false}
          />
          <TextField
            label="Senha"
            value={reauthPassword}
            onChangeText={setReauthPassword}
            placeholder="Sua senha"
            secureTextEntry
            autoCapitalize="none"
            autoComplete="password"
            textContentType="password"
            editable={!reauthBusy}
            onSubmitEditing={() => void submitReauthentication()}
          />
          {reauthError ? <Banner kind="error">{reauthError}</Banner> : null}
        </View>
      </Sheet>
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
    backgroundColor: colors.chrome,
  },
  boot: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    gap: space.md,
    backgroundColor: colors.chrome,
  },
  bootMark: {
    color: colors.copperBright,
    fontFamily: monoFont,
    fontSize: 34,
    fontWeight: '700',
  },
  bootText: {
    color: colors.onChromeMuted,
    fontFamily: monoFont,
    fontSize: 11,
    letterSpacing: 1,
    textTransform: 'uppercase',
  },
  chrome: {
    backgroundColor: colors.chrome,
  },
  appBar: {
    minHeight: sizes.appBar,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: space.md,
    paddingHorizontal: space.lg,
    paddingVertical: space.sm,
    borderBottomWidth: 1,
    borderBottomColor: colors.chromeLine,
  },
  identity: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.md,
    flex: 1,
    minWidth: 0,
  },
  brandMark: {
    width: 36,
    height: 36,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: radius.sm,
    borderWidth: 1,
    borderColor: colors.copper,
    backgroundColor: colors.chromeRaised,
  },
  brandLetter: {
    color: colors.copperBright,
    fontFamily: monoFont,
    fontSize: 19,
    fontWeight: '700',
  },
  identityText: {
    flex: 1,
    minWidth: 0,
  },
  brandName: {
    color: colors.onChrome,
    fontSize: 14,
    fontWeight: '700',
  },
  userLine: {
    marginTop: 1,
    color: colors.onChromeMuted,
    fontFamily: monoFont,
    fontSize: 10,
  },
  appBarRight: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.sm,
  },
  roleBadge: {
    paddingHorizontal: space.sm,
    paddingVertical: 4,
    borderRadius: radius.pill,
    borderWidth: 1,
    borderColor: colors.chromeLine,
  },
  roleText: {
    color: colors.onChromeMuted,
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 0.6,
    textTransform: 'uppercase',
  },
  signOut: {
    minHeight: sizes.control,
    minWidth: sizes.control,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: space.md,
    borderRadius: radius.sm,
    borderWidth: 1,
    borderColor: colors.chromeLine,
  },
  signOutPressed: {
    borderColor: colors.copper,
  },
  signOutText: {
    color: colors.copperBright,
    fontSize: 12,
    fontWeight: '700',
  },
  expiredBar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: space.sm,
    paddingHorizontal: space.lg,
    paddingVertical: space.sm,
    backgroundColor: colors.amberSurface,
    borderBottomWidth: 1,
    borderBottomColor: colors.copper,
  },
  expiredText: {
    flex: 1,
    color: colors.ink,
    fontSize: 12,
    fontWeight: '600',
  },
  expiredAction: {
    minHeight: 36,
    justifyContent: 'center',
    paddingHorizontal: space.md,
    borderRadius: radius.sm,
    backgroundColor: colors.copper,
  },
  expiredActionText: {
    color: colors.onChrome,
    fontSize: 12,
    fontWeight: '700',
  },
  content: {
    flex: 1,
    backgroundColor: colors.canvas,
  },
  tabBar: {
    flexDirection: 'row',
    backgroundColor: colors.chrome,
    borderTopWidth: 1,
    borderTopColor: colors.chromeLine,
    paddingTop: space.xs,
    paddingHorizontal: space.sm,
  },
  tabButton: {
    flex: 1,
    minHeight: 56,
    alignItems: 'center',
    justifyContent: 'center',
    gap: 4,
    paddingVertical: space.xs,
  },
  tabButtonPressed: {
    opacity: 0.7,
  },
  tabMark: {
    width: 22,
    height: 2,
    borderRadius: radius.pill,
    backgroundColor: 'transparent',
    marginBottom: 1,
  },
  tabMarkActive: {
    backgroundColor: colors.copperBright,
  },
  tabLabel: {
    color: colors.onChromeMuted,
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 0.5,
    textTransform: 'uppercase',
  },
  tabLabelActive: {
    color: colors.onChrome,
  },
  sheetBody: {
    gap: space.md,
  },
  sheetActions: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
    gap: space.sm,
  },
});
