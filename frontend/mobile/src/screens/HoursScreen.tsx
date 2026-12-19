import { useCallback, useEffect, useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import {
  ApiError,
  getMyWorkHours,
  getOpenWorkShift,
  getWorkOutboxStatus,
  markWorkInterval,
  markWorkShift,
  resolveWorkOutboxItem,
  retryWorkOutboxItem,
  syncWorkOutbox,
  type AuthenticatedUser,
  type WorkShift,
} from '@/api/products';
import { AUTH_REQUIRED_OUTBOX_ERROR, type OutboxStatus } from '@/offline/outbox';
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
} from '@/ui/components';
import {
  formatDateSaoPaulo,
  formatDateTimeSaoPaulo,
  formatMinutes,
  formatTimeSaoPaulo,
  saoPauloMonthRangeUtc,
} from '@/ui/format';
import { colors, monoFont, radius, space } from '@/ui/theme';

type Props = {
  user: AuthenticatedUser | null;
  isAdmin: boolean;
  onRequestReauth?: () => void;
};

const OUTBOX_TONE: Record<
  OutboxStatus,
  'neutral' | 'copper' | 'success' | 'danger' | 'amber'
> = {
  pendente: 'amber',
  sincronizando: 'copper',
  sincronizada: 'success',
  precisa_atencao: 'danger',
  resolvida: 'neutral',
};

const OUTBOX_LABEL: Record<OutboxStatus, string> = {
  pendente: 'Pendente',
  sincronizando: 'Sincronizando',
  sincronizada: 'Sincronizada',
  precisa_atencao: 'Precisa de atenção',
  resolvida: 'Resolvida',
};

function statusTone(status: WorkShift['status']) {
  if (status === 'Aberto') return 'copper' as const;
  if (status === 'Corrigido') return 'amber' as const;
  return 'success' as const;
}

export default function HoursScreen({ user, onRequestReauth }: Props) {
  const [openShift, setOpenShift] = useState<WorkShift | null>(null);
  const [workShifts, setWorkShifts] = useState<WorkShift[]>([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [workBusy, setWorkBusy] = useState(false);
  const [syncing, setSyncing] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [offlineOutbox, setOfflineOutbox] = useState<
    Awaited<ReturnType<typeof getWorkOutboxStatus>>
  >([]);

  const refreshOfflineOutbox = useCallback(async () => {
    try {
      setOfflineOutbox(await getWorkOutboxStatus());
    } catch {
      setOfflineOutbox([]);
    }
  }, []);

  const loadWorkHours = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const open = await getOpenWorkShift();
      setOpenShift(open);
      const range = saoPauloMonthRangeUtc();
      setWorkShifts(await getMyWorkHours(range.start, range.end));
    } catch (loadError) {
      setError(
        loadError instanceof Error
          ? loadError.message
          : 'Não foi possível carregar os horários.',
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    async function load() {
      await loadWorkHours();
      await refreshOfflineOutbox();
    }
    void load();
  }, [loadWorkHours, refreshOfflineOutbox]);

  async function handleMarkShift(action: 'start' | 'end') {
    setWorkBusy(true);
    setError('');
    setNotice('');
    try {
      if (!user) throw new Error('Entre novamente para registrar horas.');
      const shift = await markWorkShift(action, user);
      setOpenShift(shift.status === 'Aberto' ? shift : null);
      setNotice(action === 'start' ? 'Entrada registrada.' : 'Saída registrada.');
      await Promise.all([loadWorkHours(), refreshOfflineOutbox()]);
    } catch (markError) {
      if (markError instanceof ApiError && markError.status === 0) {
        setNotice(markError.message);
        await refreshOfflineOutbox();
      } else {
        setError(
          markError instanceof Error
            ? markError.message
            : 'Não foi possível registrar o turno.',
        );
      }
    } finally {
      setWorkBusy(false);
    }
  }

  async function handleMarkInterval(action: 'start' | 'end') {
    setWorkBusy(true);
    setError('');
    setNotice('');
    try {
      const shift = await markWorkInterval(action);
      setOpenShift(shift.status === 'Aberto' ? shift : null);
      setNotice(action === 'start' ? 'Intervalo iniciado.' : 'Intervalo encerrado.');
      await loadWorkHours();
    } catch (markError) {
      setError(
        markError instanceof Error
          ? markError.message
          : 'Não foi possível registrar o intervalo.',
      );
    } finally {
      setWorkBusy(false);
    }
  }

  async function synchronize() {
    if (!user) return;
    setSyncing(true);
    setError('');
    setNotice('');
    try {
      const result = await syncWorkOutbox(user);
      await refreshOfflineOutbox();
      if (result.synchronized > 0) {
        await loadWorkHours();
      }
      const parts: string[] = [];
      if (result.synchronized > 0) {
        parts.push(`${result.synchronized} sincronizada(s).`);
      }
      if (result.pending > 0) {
        parts.push(`${result.pending} ainda pendente(s) por falta de conexão.`);
      }
      if (result.attention > 0) {
        setError(`${result.attention} ação(ões) precisam de atenção.`);
      }
      if (parts.length > 0) setNotice(parts.join(' '));
    } catch (syncError) {
      setError(
        syncError instanceof Error
          ? syncError.message
          : 'Não foi possível sincronizar a fila.',
      );
    } finally {
      setSyncing(false);
    }
  }

  async function handleRetryItem(operationId: string, lastError: string | null) {
    if (!user) return;
    if (lastError === AUTH_REQUIRED_OUTBOX_ERROR && onRequestReauth) {
      onRequestReauth();
      return;
    }
    await retryWorkOutboxItem(operationId, user);
    await synchronize();
  }

  async function handleResolveItem(operationId: string) {
    if (!user) return;
    await resolveWorkOutboxItem(operationId, user);
    setNotice('Item marcado como resolvido na trilha local.');
    await refreshOfflineOutbox();
  }

  const ownOutbox = offlineOutbox.filter((item) => item.userId === user?.id);
  const openInterval = openShift?.intervals.find(
    (interval) => interval.endedAtUtc === null,
  );

  return (
    <View style={styles.screen}>
      <ScreenScroll
        refreshing={refreshing}
        onRefresh={() => {
          setRefreshing(true);
          void Promise.all([loadWorkHours(), refreshOfflineOutbox()]).finally(
            () => setRefreshing(false),
          );
        }}
      >
        <ScreenHeader
          eyebrow="Jornada"
          title="Registro de horas"
          intro="Entrada, saída e intervalos do seu turno. Ações sem conexão ficam na fila local até sincronizar."
          topRight={
            <IconButton
              icon="refresh"
              accessibilityLabel="Atualizar registro de horas"
              onPress={() => void loadWorkHours()}
              disabled={loading || workBusy}
            />
          }
        />

        {error ? <Banner kind="error">{error}</Banner> : null}
        {notice ? <Banner kind="success">{notice}</Banner> : null}

        <Panel
          kicker="Agora"
          title={openShift ? 'Turno em andamento' : 'Sem turno aberto'}
          action={
            openShift ? (
              <Badge tone="copper">Aberto</Badge>
            ) : (
              <Badge>Fechado</Badge>
            )
          }
        >
          {loading ? (
            <LoadingState label="Consultando turno…" />
          ) : openShift ? (
            <>
              <Row
                first
                title={
                  <Text style={styles.shiftTime}>
                    Entrada {formatDateTimeSaoPaulo(openShift.startedAtUtc)}
                  </Text>
                }
                meta={
                  <Text style={styles.rowMeta}>
                    {openInterval
                      ? `Intervalo em andamento desde ${formatTimeSaoPaulo(openInterval.startedAtUtc)}.`
                      : 'Sem intervalo aberto.'}
                  </Text>
                }
                value={
                  <View style={styles.metric}>
                    <Text style={styles.metricValue}>
                      {formatMinutes(openShift.netMinutes)}
                    </Text>
                    <Text style={styles.metricLabel}>líquido</Text>
                  </View>
                }
              />
              <View style={styles.actionsBlock}>
                <Button
                  label="Registrar saída"
                  variant="primary"
                  onPress={() => void handleMarkShift('end')}
                  busy={workBusy}
                />
                <Button
                  label={openInterval ? 'Encerrar intervalo' : 'Iniciar intervalo'}
                  onPress={() => void handleMarkInterval(openInterval ? 'end' : 'start')}
                  disabled={workBusy}
                />
              </View>
            </>
          ) : (
            <>
              <Row
                first
                meta={
                  <Text style={styles.rowMeta}>
                    Registre a entrada ao começar o turno. O fuso usado é o de São
                    Paulo.
                  </Text>
                }
              />
              <View style={styles.actionsBlock}>
                <Button
                  label="Registrar entrada"
                  variant="primary"
                  onPress={() => void handleMarkShift('start')}
                  busy={workBusy}
                />
              </View>
            </>
          )}
        </Panel>

        <Panel
          kicker="Mês atual"
          title="Turnos registrados"
          action={<Badge>{workShifts.length}</Badge>}
        >
          {loading ? (
            <LoadingState />
          ) : workShifts.length === 0 ? (
            <EmptyState
              title="Nenhum turno neste mês"
              description="Os turnos aparecem aqui depois do primeiro registro."
            />
          ) : (
            workShifts.map((shift, index) => (
              <View
                key={shift.id}
                style={[styles.shiftCard, index === 0 && styles.shiftCardFirst]}
              >
                <View style={styles.shiftCardHead}>
                  <Text style={styles.shiftTime}>
                    {formatDateSaoPaulo(shift.startedAtUtc)}
                  </Text>
                  <Badge tone={statusTone(shift.status)}>{shift.status}</Badge>
                </View>

                <Text style={styles.rowMeta}>
                  Entrada {formatTimeSaoPaulo(shift.startedAtUtc)} ·{' '}
                  {shift.endedAtUtc
                    ? `Saída ${formatTimeSaoPaulo(shift.endedAtUtc)}`
                    : 'Em aberto'}
                </Text>

                <View style={styles.shiftMetricsGrid}>
                  <View style={styles.shiftMetricBox}>
                    <Text style={styles.shiftMetricLabel}>Bruto</Text>
                    <Text style={styles.shiftMetricVal}>
                      {formatMinutes(shift.grossMinutes)}
                    </Text>
                  </View>
                  <View style={styles.shiftMetricBox}>
                    <Text style={styles.shiftMetricLabel}>Intervalo</Text>
                    <Text style={styles.shiftMetricVal}>
                      {formatMinutes(shift.breakMinutes)}
                    </Text>
                  </View>
                  <View style={styles.shiftMetricBox}>
                    <Text style={styles.shiftMetricLabel}>Líquido</Text>
                    <Text
                      style={[styles.shiftMetricVal, styles.shiftMetricNet]}
                    >
                      {formatMinutes(shift.netMinutes)}
                    </Text>
                  </View>
                </View>
              </View>
            ))
          )}
        </Panel>

        <Panel
          kicker="Offline"
          title="Fila de sincronização"
          action={
            <Button
              label="Sincronizar"
              onPress={() => void synchronize()}
              busy={syncing}
              disabled={!user}
            />
          }
          footer={
            <Text style={styles.panelFootText}>
              Somente ações do seu usuário aparecem nesta fila. Erros permanentes
              ficam marcados como “precisa de atenção” até nova tentativa ou
              resolução explícita.
            </Text>
          }
        >
          {ownOutbox.length === 0 ? (
            <EmptyState title="Nenhuma ação offline" />
          ) : (
            ownOutbox.map((item, index) => (
              <View key={item.operationId}>
                <Row
                  first={index === 0}
                  title={
                    <Text style={styles.shiftTime}>
                      {item.type === 'work_shift_start' ? 'Entrada' : 'Saída'}
                    </Text>
                  }
                  meta={
                    <Text style={styles.rowMeta}>
                      Criada em {formatDateTimeSaoPaulo(item.createdAtUtc)}
                      {item.lastError ? `\n${item.lastError}` : ''}
                    </Text>
                  }
                  value={
                    <Badge tone={OUTBOX_TONE[item.status]}>
                      {OUTBOX_LABEL[item.status]}
                    </Badge>
                  }
                />
                {item.status === 'precisa_atencao' && (
                  <View style={styles.outboxItemActions}>
                    <Button
                      label={
                        item.lastError === AUTH_REQUIRED_OUTBOX_ERROR
                          ? 'Reautenticar'
                          : 'Tentar novamente'
                      }
                      variant="secondary"
                      onPress={() =>
                        void handleRetryItem(item.operationId, item.lastError)
                      }
                      disabled={syncing}
                    />
                    <Button
                      label="Marcar resolvida"
                      variant="ghost"
                      onPress={() => void handleResolveItem(item.operationId)}
                      disabled={syncing}
                    />
                  </View>
                )}
              </View>
            ))
          )}
        </Panel>
      </ScreenScroll>
    </View>
  );
}

const styles = StyleSheet.create({
  screen: {
    flex: 1,
    backgroundColor: colors.canvas,
  },
  rowMeta: {
    color: colors.muted,
    fontSize: 12,
    lineHeight: 18,
  },
  shiftTime: {
    color: colors.ink,
    fontSize: 15,
    fontWeight: '700',
  },
  shiftCard: {
    paddingVertical: space.md,
    borderTopWidth: 1,
    borderTopColor: colors.lineSoft,
    gap: 6,
  },
  shiftCardFirst: {
    borderTopWidth: 0,
  },
  shiftCardHead: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: space.sm,
  },
  shiftMetricsGrid: {
    flexDirection: 'row',
    gap: space.xs,
    marginTop: 4,
    paddingVertical: space.sm,
    paddingHorizontal: space.sm,
    borderRadius: radius.sm,
    backgroundColor: colors.surfaceMuted,
  },
  shiftMetricBox: {
    flex: 1,
    gap: 2,
  },
  shiftMetricLabel: {
    color: colors.muted,
    fontFamily: monoFont,
    fontSize: 10,
    fontWeight: '700',
    letterSpacing: 0.5,
    textTransform: 'uppercase',
  },
  shiftMetricVal: {
    color: colors.ink,
    fontFamily: monoFont,
    fontSize: 12,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  shiftMetricNet: {
    color: colors.copperStrong,
  },
  actionsBlock: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
    paddingVertical: space.md,
  },
  outboxItemActions: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: space.sm,
    paddingBottom: space.md,
  },
  metric: {
    alignItems: 'flex-end',
  },
  metricValue: {
    color: colors.copperStrong,
    fontSize: 18,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  metricLabel: {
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
});
