const brl = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
})

const integer = new Intl.NumberFormat('pt-BR', {
  maximumFractionDigits: 0,
})

const saoPauloMonth = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
})

const dateTimeSaoPaulo = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  dateStyle: 'short',
  timeStyle: 'short',
})

const dateSaoPaulo = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  dateStyle: 'short',
})

const dateInputSaoPaulo = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
})

/**
 * Formata um valor monetário em BRL.
 * `null`/`undefined` viram travessão, nunca zero inventado.
 */
export function formatBRL(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—'
  return brl.format(value)
}

/** Inteiro com separador de milhar pt-BR. */
export function formatInteger(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—'
  return integer.format(value)
}

/** Data e hora no fuso de São Paulo, independente do fuso do navegador. */
export function formatDateTimeSaoPaulo(
  value: string | Date | null | undefined,
): string {
  const date = toDate(value)
  return date ? dateTimeSaoPaulo.format(date) : '—'
}

/** Data (sem hora) no fuso de São Paulo. */
export function formatDateSaoPaulo(
  value: string | Date | null | undefined,
): string {
  const date = toDate(value)
  return date ? dateSaoPaulo.format(date) : '—'
}

/** Data no formato `yyyy-MM-dd` para `<input type="date">`, em São Paulo. */
export function saoPauloDateInput(value: Date = new Date()): string {
  return dateInputSaoPaulo.format(value)
}

/** Soma dias a uma data `yyyy-MM-dd`, sem depender do fuso do navegador. */
export function addDaysToDateInput(date: string, days: number): string {
  const [year, month, day] = date.split('-').map(Number)
  return new Date(Date.UTC(year, month - 1, day + days))
    .toISOString()
    .slice(0, 10)
}

/**
 * Primeiro e último dia do mês corrente em São Paulo, no formato de
 * `<input type="date">`. O fim é inclusivo.
 */
export function saoPauloMonthInputRange(reference: Date = new Date()): {
  start: string
  end: string
} {
  const parts = dateInputSaoPaulo.formatToParts(reference)
  const year = Number(parts.find((part) => part.type === 'year')?.value)
  const month = Number(parts.find((part) => part.type === 'month')?.value)
  const lastDay = new Date(Date.UTC(year, month, 0)).getUTCDate()
  return {
    start: `${year}-${String(month).padStart(2, '0')}-01`,
    end: `${year}-${String(month).padStart(2, '0')}-${String(lastDay).padStart(2, '0')}`,
  }
}

/**
 * Início de um dia em São Paulo, convertido para ISO UTC.
 * São Paulo opera em UTC-3 sem horário de verão desde 2019.
 */
export function saoPauloDateStartUtc(date: string): string {
  return new Date(`${date}T00:00:00-03:00`).toISOString()
}

/**
 * Converte um valor de `<input type="datetime-local">` (horário de parede de
 * São Paulo) para ISO UTC. Retorna `null` para entrada inválida ou vazia.
 */
export function saoPauloDateTimeToUtc(value: string): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) return null
  const date = new Date(`${value}:00-03:00`)
  return Number.isNaN(date.getTime()) ? null : date.toISOString()
}

function toDate(value: string | Date | null | undefined): Date | null {
  if (!value) return null
  const date = value instanceof Date ? value : new Date(value)
  return Number.isNaN(date.getTime()) ? null : date
}

/**
 * Intervalo do mês corrente (fuso de São Paulo) em ISO UTC, com limites
 * [start, end).
 *
 * O backend de relatórios exige DateTimeOffset com timezone explícito; enviar
 * apenas `yyyy-MM-dd` deixa a fronteira do mês depender do fuso do servidor.
 * São Paulo opera em UTC-3 sem horário de verão desde 2019, então a meia-noite
 * local equivale a 03:00 UTC.
 */
export function monthRangeUtc(reference: Date = new Date()): {
  start: string
  end: string
} {
  const parts = saoPauloMonth.formatToParts(reference)
  const year = Number(parts.find((part) => part.type === 'year')?.value)
  const month = Number(parts.find((part) => part.type === 'month')?.value)
  return {
    start: new Date(Date.UTC(year, month - 1, 1, 3)).toISOString(),
    end: new Date(Date.UTC(year, month, 1, 3)).toISOString(),
  }
}

/** Converte `yyyy-MM-dd` em `dd/mm/aaaa` sem depender de fuso local. */
export function formatDateOnlyPtBr(value: string): string {
  const [year, month, day] = value.split('-')
  return year && month && day ? `${day}/${month}/${year}` : value
}

/**
 * Evita duplicar prefixos como "Mesa Mesa 01" ou "Mesa Balcão 01".
 */
export function formatTableLabel(rawName: string | null | undefined): string {
  const trimmed = (rawName ?? '').trim()
  if (!trimmed) return 'Mesa'
  if (/^(mesa|balc[aã]o|comanda|quiosque|deck|varanda|vip)\b/i.test(trimmed)) {
    return trimmed
  }
  return `Mesa ${trimmed}`
}

/**
 * Tempo decorrido amigável desde um instante ISO UTC (ex.: "14 min", "1 h 35 min").
 */
export function formatElapsedSince(
  value: string | Date | null | undefined,
  referenceMs: number = Date.now(),
): string {
  const date = toDate(value)
  if (!date) return '—'
  const diffMinutes = Math.max(
    0,
    Math.floor((referenceMs - date.getTime()) / 60_000),
  )
  if (diffMinutes < 1) return 'agora'
  if (diffMinutes < 60) return `${diffMinutes} min`
  const hours = Math.floor(diffMinutes / 60)
  const mins = diffMinutes % 60
  if (hours < 24) {
    return mins > 0 ? `${hours} h ${mins} min` : `${hours} h`
  }
  const days = Math.floor(hours / 24)
  const remHours = hours % 24
  return remHours > 0 ? `${days} d ${remHours} h` : `${days} d`
}
