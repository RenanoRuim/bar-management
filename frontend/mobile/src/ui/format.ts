const brl = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
});

const integer = new Intl.NumberFormat('pt-BR', {
  maximumFractionDigits: 0,
});

const saoPauloMonth = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
});

const dateInputSaoPaulo = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
});

const dateTimeSaoPaulo = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});

const timeSaoPaulo = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  hour: '2-digit',
  minute: '2-digit',
});

/** Valor monetário em BRL. `null`/`undefined`/NaN viram travessão. */
export function formatBRL(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  return brl.format(value);
}

/** Inteiro com separador de milhar pt-BR. */
export function formatInteger(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  return integer.format(value);
}

function toDate(value: string | Date | null | undefined): Date | null {
  if (!value) return null;
  const date = value instanceof Date ? value : new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** Data e hora no fuso de São Paulo, independente do fuso do aparelho. */
export function formatDateTimeSaoPaulo(
  value: string | Date | null | undefined,
): string {
  const date = toDate(value);
  return date ? dateTimeSaoPaulo.format(date) : '—';
}

/** Hora (HH:mm) no fuso de São Paulo. */
export function formatTimeSaoPaulo(
  value: string | Date | null | undefined,
): string {
  const date = toDate(value);
  return date ? timeSaoPaulo.format(date) : '—';
}

/** Data (dd/mm/aaaa) no fuso de São Paulo. */
export function formatDateSaoPaulo(
  value: string | Date | null | undefined,
): string {
  const date = toDate(value);
  return date ? dateInputSaoPaulo.format(date).split('-').reverse().join('/') : '—';
}

/** Data `yyyy-MM-dd` de hoje no fuso de São Paulo. */
export function saoPauloDateInput(reference: Date = new Date()): string {
  return dateInputSaoPaulo.format(reference);
}

/** Converte `yyyy-MM-dd` em `dd/mm/aaaa` sem passar pelo fuso do aparelho. */
export function formatDateInput(value: string): string {
  const [year, month, day] = value.split('-');
  return year && month && day ? `${day}/${month}/${year}` : value;
}

/** Soma dias a uma data `yyyy-MM-dd`, sem depender do fuso do aparelho. */
export function addDaysToDateInput(date: string, days: number): string {
  const [year, month, day] = date.split('-').map(Number);
  return new Date(Date.UTC(year, month - 1, day + days))
    .toISOString()
    .slice(0, 10);
}

/**
 * Intervalo do mês corrente (fuso de São Paulo) em ISO UTC, com limites
 * `[start, end)`. São Paulo opera em UTC-3 sem horário de verão desde 2019.
 */
export function saoPauloMonthRangeUtc(reference: Date = new Date()): {
  start: string;
  end: string;
} {
  const parts = saoPauloMonth.formatToParts(reference);
  const year = Number(parts.find((part) => part.type === 'year')?.value);
  const month = Number(parts.find((part) => part.type === 'month')?.value);
  return {
    start: new Date(Date.UTC(year, month - 1, 1, 3)).toISOString(),
    end: new Date(Date.UTC(year, month, 1, 3)).toISOString(),
  };
}

/** Duração em minutos como "2 h 45 min" (nunca inventa segundos). */
export function formatMinutes(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  const total = Math.round(value);
  const hours = Math.floor(total / 60);
  const minutes = total % 60;
  if (hours === 0) return `${minutes} min`;
  if (minutes === 0) return `${hours} h`;
  return `${hours} h ${minutes} min`;
}

/** Aceita vírgula ou ponto como separador decimal. */
export function parseDecimal(value: string): number {
  return Number(value.trim().replace(',', '.'));
}

/** Data de calendário válida no formato `yyyy-MM-dd`. */
export function isValidDateInput(value: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(value) &&
    !Number.isNaN(new Date(`${value}T00:00:00-03:00`).getTime());
}

/** Aplica máscara `DD/MM/AAAA` enquanto o usuário digita números. */
export function applyBrDateMask(raw: string): string {
  const digits = raw.replace(/\D/g, '').slice(0, 8);
  if (digits.length <= 2) return digits;
  if (digits.length <= 4) return `${digits.slice(0, 2)}/${digits.slice(2)}`;
  return `${digits.slice(0, 2)}/${digits.slice(2, 4)}/${digits.slice(4)}`;
}

/** Converte `DD/MM/AAAA` válido em `yyyy-MM-dd`, ou retorna `null`. */
export function parseBrDateToIso(brValue: string): string | null {
  const trimmed = brValue.trim();
  const match = trimmed.match(/^(\d{2})\/(\d{2})\/(\d{4})$/);
  if (!match) return null;
  const day = Number(match[1]);
  const month = Number(match[2]);
  const year = Number(match[3]);
  if (month < 1 || month > 12 || day < 1 || year < 2000 || year > 2100) {
    return null;
  }
  const check = new Date(Date.UTC(year, month - 1, day));
  if (
    check.getUTCFullYear() !== year ||
    check.getUTCMonth() !== month - 1 ||
    check.getUTCDate() !== day
  ) {
    return null;
  }
  const iso = `${String(year).padStart(4, '0')}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
  return isValidDateInput(iso) ? iso : null;
}

/** Evita duplicar prefixos como "Mesa Mesa 01" ou "Mesa Balcão 01". */
export function formatTableLabel(rawName: string | null | undefined): string {
  const trimmed = (rawName ?? '').trim();
  if (!trimmed) return 'Mesa';
  if (/^(mesa|balc[aã]o|comanda|quiosque|deck|varanda|vip)\b/i.test(trimmed)) {
    return trimmed;
  }
  return `Mesa ${trimmed}`;
}

/** Tempo decorrido amigável desde um instante ISO UTC (ex.: "14 min", "1 h 35 min"). */
export function formatElapsedSince(
  value: string | Date | null | undefined,
  referenceMs: number = Date.now(),
): string {
  const date = toDate(value);
  if (!date) return '—';
  const diffMinutes = Math.max(
    0,
    Math.floor((referenceMs - date.getTime()) / 60_000),
  );
  if (diffMinutes < 1) return 'agora';
  if (diffMinutes < 60) return `${diffMinutes} min`;
  const hours = Math.floor(diffMinutes / 60);
  const mins = diffMinutes % 60;
  if (hours < 24) {
    return mins > 0 ? `${hours} h ${mins} min` : `${hours} h`;
  }
  const days = Math.floor(hours / 24);
  const remHours = hours % 24;
  return remHours > 0 ? `${days} d ${remHours} h` : `${days} d`;
}
