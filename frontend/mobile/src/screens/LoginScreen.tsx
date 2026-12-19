import { useState } from 'react';
import {
  KeyboardAvoidingView,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import {
  clearAccessToken,
  getApiBaseUrl,
  getDefaultApiBaseUrl,
  login,
  resetCustomApiBaseUrl,
  setCustomApiBaseUrl,
  storeAccessToken,
  type AuthenticatedUser,
} from '@/api/products';
import { Banner, Button, TextField } from '@/ui/components';
import { colors, monoFont, radius, space } from '@/ui/theme';

type Props = {
  onLogin: (user: AuthenticatedUser) => void;
  initialError?: string;
};

export default function LoginScreen({ onLogin, initialError }: Props) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(initialError ?? '');
  const [serverOpen, setServerOpen] = useState(false);
  const [activeApiUrl, setActiveApiUrl] = useState(() => getApiBaseUrl());
  const [serverUrlDraft, setServerUrlDraft] = useState(() => getApiBaseUrl());
  const [serverNotice, setServerNotice] = useState('');

  async function submitLogin() {
    if (!email.trim() || !password) {
      setError('Informe e-mail e senha.');
      return;
    }
    setBusy(true);
    setError('');
    try {
      const result = await login(email.trim(), password);
      await storeAccessToken(result.accessToken);
      setPassword('');
      onLogin(result.user);
    } catch (loginError) {
      await clearAccessToken();
      setError(
        loginError instanceof Error
          ? loginError.message
          : 'Não foi possível entrar.',
      );
    } finally {
      setBusy(false);
    }
  }

  async function saveServerUrl() {
    setError('');
    setServerNotice('');
    try {
      const saved = await setCustomApiBaseUrl(serverUrlDraft);
      setActiveApiUrl(saved);
      setServerUrlDraft(saved);
      setServerNotice(`Servidor atualizado para ${saved}`);
    } catch (saveError) {
      setError(
        saveError instanceof Error
          ? saveError.message
          : 'Endereço de servidor inválido.',
      );
    }
  }

  async function restoreDefaultServerUrl() {
    setError('');
    setServerNotice('');
    const restored = await resetCustomApiBaseUrl();
    setActiveApiUrl(restored);
    setServerUrlDraft(restored);
    setServerNotice(`Endereço restaurado para ${restored}`);
  }

  return (
    <SafeAreaView style={styles.screen} edges={['top', 'bottom']}>
      <KeyboardAvoidingView
        style={styles.flex}
        behavior={Platform.OS === 'ios' ? 'padding' : undefined}
      >
        <ScrollView
          contentContainerStyle={styles.content}
          keyboardShouldPersistTaps="handled"
          showsVerticalScrollIndicator={false}
        >
          <View style={styles.brandRow}>
            <View style={styles.brandMark}>
              <Text style={styles.brandLetter}>B</Text>
            </View>
            <View>
              <Text style={styles.brandName}>Bar Management</Text>
              <Text style={styles.brandVersion}>V2 · operação</Text>
            </View>
          </View>

          <View style={styles.card}>
            <Text style={styles.eyebrow}>Acesso restrito</Text>
            <Text style={styles.title} accessibilityRole="header">
              Entrar
            </Text>
            <Text style={styles.subtitle}>
              Use a conta fornecida pelo Admin para abrir o turno.
            </Text>

            <View style={styles.form}>
              <TextField
                label="E-mail"
                value={email}
                onChangeText={setEmail}
                placeholder="nome@estabelecimento.com"
                keyboardType="email-address"
                autoCapitalize="none"
                autoComplete="email"
                textContentType="emailAddress"
                editable={!busy}
              />
              <TextField
                label="Senha"
                value={password}
                onChangeText={setPassword}
                placeholder="Sua senha"
                secureTextEntry
                autoCapitalize="none"
                autoComplete="password"
                textContentType="password"
                editable={!busy}
                onSubmitEditing={() => void submitLogin()}
              />
            </View>

            {error ? <Banner kind="error">{error}</Banner> : null}
            {serverNotice ? <Banner kind="success">{serverNotice}</Banner> : null}

            <Button
              label="Entrar"
              onPress={() => void submitLogin()}
              variant="primary"
              busy={busy}
              disabled={!email.trim() || !password}
            />

            <Pressable
              onPress={() => setServerOpen((prev) => !prev)}
              accessibilityRole="button"
              accessibilityState={{ expanded: serverOpen }}
              accessibilityLabel="Configurações avançadas de conexão"
              style={styles.serverToggle}
            >
              <Text style={styles.serverToggleText}>
                {serverOpen ? 'Ocultar avançado' : 'Avançado'}
              </Text>
            </Pressable>

            {serverOpen ? (
              <View style={styles.serverBox}>
                <Text style={styles.serverCurrentHint}>
                  Conectando a {activeApiUrl}
                </Text>
                <TextField
                  label="Endereço do servidor"
                  value={serverUrlDraft}
                  onChangeText={setServerUrlDraft}
                  placeholder={getDefaultApiBaseUrl()}
                  autoCapitalize="none"
                  keyboardType="url"
                  editable={!busy}
                />
                <View style={styles.serverActions}>
                  <Button
                    label="Salvar endereço"
                    variant="secondary"
                    onPress={() => void saveServerUrl()}
                    disabled={busy || !serverUrlDraft.trim()}
                  />
                  <Button
                    label="Restaurar padrão"
                    variant="ghost"
                    onPress={() => void restoreDefaultServerUrl()}
                    disabled={busy}
                  />
                </View>
              </View>
            ) : null}
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  flex: {
    flex: 1,
  },
  screen: {
    flex: 1,
    backgroundColor: colors.chrome,
  },
  content: {
    flexGrow: 1,
    justifyContent: 'center',
    paddingHorizontal: space.xl,
    paddingVertical: space.xxl,
  },
  brandRow: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: space.md,
    marginBottom: space.xl,
  },
  brandMark: {
    width: 48,
    height: 48,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: radius.md,
    borderWidth: 1,
    borderColor: colors.copper,
    backgroundColor: colors.chromeRaised,
  },
  brandLetter: {
    color: colors.copperBright,
    fontFamily: monoFont,
    fontSize: 24,
    fontWeight: '700',
  },
  brandName: {
    color: colors.onChrome,
    fontSize: 17,
    fontWeight: '700',
    letterSpacing: -0.2,
  },
  brandVersion: {
    marginTop: 2,
    color: colors.onChromeMuted,
    fontFamily: monoFont,
    fontSize: 11,
    letterSpacing: 0.9,
    textTransform: 'uppercase',
  },
  card: {
    padding: space.xl,
    borderRadius: radius.xl,
    backgroundColor: colors.surface,
  },
  eyebrow: {
    color: colors.copperStrong,
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 0.9,
    textTransform: 'uppercase',
  },
  title: {
    marginTop: space.sm,
    color: colors.ink,
    fontSize: 32,
    fontWeight: '700',
    letterSpacing: -0.9,
  },
  subtitle: {
    marginTop: space.sm,
    marginBottom: space.xl,
    color: colors.muted,
    fontSize: 14,
    lineHeight: 20,
  },
  form: {
    marginBottom: space.xs,
  },
  serverToggle: {
    alignSelf: 'flex-start',
    minHeight: 44,
    justifyContent: 'center',
    marginTop: space.md,
    paddingVertical: space.xs,
  },
  serverToggleText: {
    color: colors.muted,
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 0.6,
    textTransform: 'uppercase',
  },
  serverBox: {
    marginTop: space.xs,
    paddingTop: space.md,
    borderTopWidth: 1,
    borderTopColor: colors.lineSoft,
  },
  serverCurrentHint: {
    marginBottom: space.sm,
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
  serverActions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
  },
});
