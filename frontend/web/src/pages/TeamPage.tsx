import { useCallback, useState, type FormEvent } from 'react'
import {
  correctWorkShift,
  getEmployees,
  getTeamWorkHours,
  type EmployeeAccount,
  type WorkShift,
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
import { errorMessage, useApiResource } from '../hooks/useApiResource'
import {
  formatDateTimeSaoPaulo,
  formatInteger,
  addDaysToDateInput,
  saoPauloDateStartUtc,
  saoPauloDateTimeToUtc,
  saoPauloMonthInputRange,
} from '../lib/format'

function formatDuration(minutes: number): string {
  const total = Math.max(0, Math.round(minutes))
  const hours = Math.floor(total / 60)
  const rest = total % 60
  return hours > 0 ? `${formatInteger(hours)} h ${rest} min` : `${rest} min`
}

function statusKind(status: WorkShift['status']) {
  if (status === 'Aberto') return 'aberto' as const
  if (status === 'Corrigido') return 'corrigido' as const
  return 'fechado' as const
}

export default function TeamPage() {
  const range = saoPauloMonthInputRange()
  const [reportStart, setReportStart] = useState(range.start)
  const [reportEnd, setReportEnd] = useState(range.end)
  const [selectedEmployeeId, setSelectedEmployeeId] = useState('')
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const [correcting, setCorrecting] = useState<WorkShift | null>(null)
  const [entryValue, setEntryValue] = useState('')
  const [exitValue, setExitValue] = useState('')
  const [reason, setReason] = useState('')
  const [dialogError, setDialogError] = useState('')

  const loadEmployees = useCallback(() => getEmployees(), [])
  const employeesResource = useApiResource<EmployeeAccount[]>(loadEmployees, [])

  const load = useCallback(
    () =>
      getTeamWorkHours(
        saoPauloDateStartUtc(reportStart),
        saoPauloDateStartUtc(addDaysToDateInput(reportEnd, 1)),
        selectedEmployeeId || undefined,
      ),
    [reportStart, reportEnd, selectedEmployeeId],
  )

  const resource = useApiResource<WorkShift[]>(load, [])
  const shifts = resource.data

  function resolveEmployeeLabel(shift: WorkShift): string {
    if (shift.employeeEmail) return shift.employeeEmail
    const found = employeesResource.data.find(
      (item) => item.id === shift.employeeUserId,
    )
    return found?.email ?? 'Funcionário'
  }

  function openCorrection(shift: WorkShift) {
    setActionError('')
    setNotice('')
    setDialogError('')
    setEntryValue('')
    setExitValue('')
    setReason('')
    setCorrecting(shift)
  }

  async function submitCorrection(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!correcting) return

    const trimmedReason = reason.trim()
    if (trimmedReason.length < 3) {
      setDialogError('Descreva o motivo da correção (mínimo 3 caracteres).')
      return
    }
    if (!entryValue && !exitValue) {
      setDialogError('Informe ao menos um horário para corrigir.')
      return
    }

    const startedAtUtc = entryValue
      ? saoPauloDateTimeToUtc(entryValue)
      : null
    const endedAtUtc = exitValue ? saoPauloDateTimeToUtc(exitValue) : null

    if (entryValue && !startedAtUtc) {
      setDialogError('Entrada inválida.')
      return
    }
    if (exitValue && !endedAtUtc) {
      setDialogError('Saída inválida.')
      return
    }

    const effectiveStart = startedAtUtc ?? correcting.startedAtUtc
    if (
      endedAtUtc &&
      new Date(endedAtUtc).getTime() <= new Date(effectiveStart).getTime()
    ) {
      setDialogError('A saída precisa ser posterior à entrada.')
      return
    }

    setBusy(true)
    setDialogError('')
    setActionError('')
    setNotice('')
    try {
      await correctWorkShift(
        correcting.id,
        startedAtUtc,
        endedAtUtc,
        trimmedReason,
      )
      setCorrecting(null)
      setNotice('Correção registrada no histórico do turno.')
      await resource.reload()
    } catch (cause) {
      setDialogError(
        errorMessage(cause, 'Não foi possível registrar a correção.'),
      )
    } finally {
      setBusy(false)
    }
  }

  const columns: DataTableColumn<WorkShift>[] = [
    {
      key: 'employee',
      header: 'Colaborador',
      cell: (shift) => (
        <>
          <span className="cell-title">{resolveEmployeeLabel(shift)}</span>
          <span className="cell-meta">
            {shift.intervals.length > 0
              ? `${formatInteger(shift.intervals.length)} intervalo(s)`
              : 'Sem intervalo registrado'}
          </span>
        </>
      ),
    },
    {
      key: 'period',
      header: 'Turno',
      cell: (shift) => (
        <>
          <span className="cell-title">
            Entrada {formatDateTimeSaoPaulo(shift.startedAtUtc)}
          </span>
          <span className="cell-meta">
            {shift.endedAtUtc
              ? `Saída ${formatDateTimeSaoPaulo(shift.endedAtUtc)}`
              : 'Turno em aberto'}
          </span>
        </>
      ),
    },
    {
      key: 'duration',
      header: 'Duração líquida',
      align: 'right',
      cell: (shift) => (
        <>
          <span className="cell-title">{formatDuration(shift.netMinutes)}</span>
          <span className="cell-meta">
            Bruto {formatDuration(shift.grossMinutes)} · intervalo{' '}
            {formatDuration(shift.breakMinutes)}
          </span>
        </>
      ),
    },
    {
      key: 'status',
      header: 'Status',
      align: 'right',
      cell: (shift) => (
        <Badge kind={statusKind(shift.status)}>{shift.status}</Badge>
      ),
    },
    {
      key: 'actions',
      header: 'Ações',
      align: 'right',
      cell: (shift) => (
        <div className="row-actions">
          <Button
            variant="ghost"
            size="small"
            onClick={() => openCorrection(shift)}
            disabled={busy}
          >
            Corrigir
          </Button>
        </div>
      ),
    },
  ]

  return (
    <div>
      <PageHeader
        eyebrow="Equipe"
        title="Jornada de trabalho"
        intro="Acompanhe entradas, saídas, intervalos e correções de ponto da equipe (horário de Brasília)."
        actions={
          <Button
            variant="ghost"
            iconOnly
            aria-label="Atualizar jornada da equipe"
            title="Atualizar jornada da equipe"
            onClick={() => void resource.reload()}
            disabled={resource.loading || busy}
          >
            <Icon name="refresh" />
          </Button>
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
              <label htmlFor="jornada-funcionario">Colaborador</label>
              <select
                id="jornada-funcionario"
                className="input"
                value={selectedEmployeeId}
                onChange={(event) => setSelectedEmployeeId(event.target.value)}
                disabled={busy}
              >
                <option value="">Todos os colaboradores</option>
                {employeesResource.data.map((emp) => (
                  <option key={emp.id} value={emp.id}>
                    {emp.email}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="jornada-inicio">Data inicial</label>
              <input
                id="jornada-inicio"
                className="input"
                type="date"
                value={reportStart}
                max={reportEnd}
                onChange={(event) => setReportStart(event.target.value)}
                disabled={busy}
              />
            </div>
            <div className="field">
              <label htmlFor="jornada-fim">Data final</label>
              <input
                id="jornada-fim"
                className="input"
                type="date"
                value={reportEnd}
                min={reportStart}
                onChange={(event) => setReportEnd(event.target.value)}
                disabled={busy}
              />
            </div>
          </div>
          <div className="filter-toolbar-actions">
            <Button
              variant="ghost"
              size="small"
              onClick={() => {
                const currentMonth = saoPauloMonthInputRange()
                setReportStart(currentMonth.start)
                setReportEnd(currentMonth.end)
              }}
              disabled={busy}
            >
              Mês atual
            </Button>
          </div>
        </div>
        <Card>
          <div className="panel-head">
            <div>
              <p className="panel-kicker">Registros</p>
              <h2 className="panel-title">Turnos no período</h2>
            </div>
            <Badge>
              {resource.loading ? '—' : formatInteger(shifts.length)}
            </Badge>
          </div>

          <div className="panel-body tight">
            {resource.loading ? (
              <div className="panel-body">
                <LoadingState />
              </div>
            ) : (
              <DataTable
                columns={columns}
                rows={shifts}
                rowKey={(shift) => shift.id}
                caption="Turnos da equipe no período selecionado"
                empty={
                  <EmptyState
                    title="Nenhum turno no período"
                    description="Ajuste as datas ou aguarde novos registros de ponto."
                  />
                }
              />
            )}
          </div>
        </Card>
      </div>

      {correcting && (
        <CorrectionDialog
          shift={correcting}
          employeeLabel={resolveEmployeeLabel(correcting)}
          entryValue={entryValue}
          exitValue={exitValue}
          reason={reason}
          busy={busy}
          error={dialogError}
          onEntryChange={setEntryValue}
          onExitChange={setExitValue}
          onReasonChange={setReason}
          onSubmit={submitCorrection}
          onClose={() => setCorrecting(null)}
        />
      )}
    </div>
  )
}

function CorrectionDialog({
  shift,
  employeeLabel,
  entryValue,
  exitValue,
  reason,
  busy,
  error,
  onEntryChange,
  onExitChange,
  onReasonChange,
  onSubmit,
  onClose,
}: {
  shift: WorkShift
  employeeLabel: string
  entryValue: string
  exitValue: string
  reason: string
  busy: boolean
  error: string
  onEntryChange: (value: string) => void
  onExitChange: (value: string) => void
  onReasonChange: (value: string) => void
  onSubmit: (event: FormEvent<HTMLFormElement>) => void
  onClose: () => void
}) {
  return (
    <Dialog
      open
      title="Corrigir turno"
      onClose={busy ? () => undefined : onClose}
    >
      <p className="dialog-context">
        <strong>{employeeLabel}</strong>
        <span>
          Entrada atual {formatDateTimeSaoPaulo(shift.startedAtUtc)} · saída{' '}
          {shift.endedAtUtc
            ? formatDateTimeSaoPaulo(shift.endedAtUtc)
            : 'em aberto'}
        </span>
      </p>
      <form onSubmit={onSubmit}>
        <div className="dialog-grid">
          <FormField id="correcao-entrada" label="Nova entrada">
            <input
              type="datetime-local"
              value={entryValue}
              onChange={(event) => onEntryChange(event.target.value)}
              disabled={busy}
            />
          </FormField>
          <FormField id="correcao-saida" label="Nova saída">
            <input
              type="datetime-local"
              value={exitValue}
              onChange={(event) => onExitChange(event.target.value)}
              disabled={busy}
            />
          </FormField>
        </div>
        <p className="field-hint">
          Horários de São Paulo. Deixe um campo vazio para manter o valor
          atual. A correção fica registrada com o seu usuário.
        </p>
        <FormField id="correcao-motivo" label="Justificativa">
          <textarea
            value={reason}
            onChange={(event) => onReasonChange(event.target.value)}
            placeholder="Ex.: ponto encerrado sem registrar a saída"
            disabled={busy}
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
            {busy ? 'Registrando…' : 'Registrar correção'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
