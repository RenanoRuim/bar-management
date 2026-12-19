import * as SQLite from 'expo-sqlite';
import type { AuthenticatedUser } from '@/api/products';

export type OutboxStatus =
  | 'pendente'
  | 'sincronizando'
  | 'sincronizada'
  | 'precisa_atencao'
  | 'resolvida';

export const AUTH_REQUIRED_OUTBOX_ERROR = 'Reautenticação necessária.';

export type OutboxOperationType =
  | 'work_shift_start'
  | 'work_shift_end';

export type OutboxItem = {
  id: number;
  operationId: string;
  userId: string;
  type: OutboxOperationType;
  payloadJson: string;
  createdAtUtc: string;
  status: OutboxStatus;
  attemptCount: number;
  lastError: string | null;
  serverResponseJson: string | null;
};

export type CatalogCacheEntry = {
  entityType: 'product' | 'dish';
  entityId: string;
  json: string;
  cachedAtUtc: string;
};

export type DraftOrder = {
  id: number;
  userId: string;
  tableId: string;
  payloadJson: string;
  createdAtUtc: string;
};

let databasePromise: Promise<SQLite.SQLiteDatabase> | null = null;
let initPromise: Promise<void> | null = null;
let operationQueue: Promise<unknown> = Promise.resolve();

function getDatabase(): Promise<SQLite.SQLiteDatabase> {
  if (!databasePromise) {
    databasePromise = SQLite.openDatabaseAsync('bar-management-offline.db').catch(
      (error) => {
        databasePromise = null;
        throw error;
      },
    );
  }
  return databasePromise;
}

function enqueueDbOperation<T>(task: () => Promise<T>): Promise<T> {
  const next = operationQueue.then(task, task);
  operationQueue = next.then(
    () => undefined,
    () => undefined,
  );
  return next;
}

export function initializeOfflineDatabase(): Promise<void> {
  if (!initPromise) {
    initPromise = enqueueDbOperation(async () => {
      const database = await getDatabase();
      await database.execAsync(`
        PRAGMA journal_mode = WAL;

        CREATE TABLE IF NOT EXISTS catalog_cache (
          entity_type TEXT NOT NULL,
          entity_id TEXT NOT NULL,
          json TEXT NOT NULL,
          cached_at_utc TEXT NOT NULL,
          PRIMARY KEY (entity_type, entity_id)
        );

        CREATE TABLE IF NOT EXISTS work_outbox (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          operation_id TEXT NOT NULL UNIQUE,
          user_id TEXT NOT NULL,
          type TEXT NOT NULL,
          payload_json TEXT NOT NULL,
          created_at_utc TEXT NOT NULL,
          status TEXT NOT NULL,
          attempt_count INTEGER NOT NULL DEFAULT 0,
          last_error TEXT,
          server_response_json TEXT
        );

        CREATE TABLE IF NOT EXISTS draft_orders (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          user_id TEXT NOT NULL,
          table_id TEXT NOT NULL,
          payload_json TEXT NOT NULL,
          created_at_utc TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS idx_work_outbox_status
          ON work_outbox(status);
      `);
    }).catch((error) => {
      initPromise = null;
      throw error;
    });
  }
  return initPromise;
}

export async function cacheCatalog(
  entityType: 'product' | 'dish',
  entries: ({ id: string } & Record<string, unknown>)[],
): Promise<void> {
  await initializeOfflineDatabase();
  await enqueueDbOperation(async () => {
    const database = await getDatabase();
    await database.withTransactionAsync(async () => {
      await database.runAsync(
        'DELETE FROM catalog_cache WHERE entity_type = ?',
        [entityType],
      );
      const cachedAtUtc = new Date().toISOString();
      for (const entry of entries) {
        await database.runAsync(
          `INSERT INTO catalog_cache
           (entity_type, entity_id, json, cached_at_utc)
           VALUES (?, ?, ?, ?)`,
          [
            entityType,
            entry.id,
            JSON.stringify(entry),
            cachedAtUtc,
          ],
        );
      }
    });
  });
}

export async function readCatalogCache(
  entityType: 'product' | 'dish',
): Promise<CatalogCacheEntry[]> {
  await initializeOfflineDatabase();
  return enqueueDbOperation(async () => {
    const database = await getDatabase();
    return database.getAllAsync<CatalogCacheEntry>(
      'SELECT entity_type AS entityType, entity_id AS entityId, json, cached_at_utc AS cachedAtUtc FROM catalog_cache WHERE entity_type = ?',
      [entityType],
    );
  });
}

export async function addWorkOutboxItem(
  operationId: string,
  user: AuthenticatedUser,
  type: OutboxOperationType,
  payload: Record<string, unknown>,
): Promise<OutboxItem> {
  await initializeOfflineDatabase();
  return enqueueDbOperation(async () => {
    const database = await getDatabase();
    const createdAtUtc = new Date().toISOString();
    await database.runAsync(
      `INSERT OR IGNORE INTO work_outbox
       (operation_id, user_id, type, payload_json, created_at_utc, status, attempt_count, last_error, server_response_json)
       VALUES (?, ?, ?, ?, ?, 'pendente', 0, NULL, NULL)`,
      [
        operationId,
        user.id,
        type,
        JSON.stringify(payload),
        createdAtUtc,
      ],
    );
    const item = await database.getFirstAsync<{
      id: number;
      operation_id: string;
      user_id: string;
      type: OutboxOperationType;
      payload_json: string;
      created_at_utc: string;
      status: OutboxStatus;
      attempt_count: number;
      last_error: string | null;
      server_response_json: string | null;
    }>(
      'SELECT id, operation_id, user_id, type, payload_json, created_at_utc, status, attempt_count, last_error, server_response_json FROM work_outbox WHERE operation_id = ?',
      [operationId],
    );
    if (!item) {
      throw new Error('Não foi possível persistir a operação offline.');
    }
    return {
      id: item.id,
      operationId: item.operation_id,
      userId: item.user_id,
      type: item.type,
      payloadJson: item.payload_json,
      createdAtUtc: item.created_at_utc,
      status: item.status,
      attemptCount: item.attempt_count,
      lastError: item.last_error,
      serverResponseJson: item.server_response_json,
    };
  });
}

export async function listWorkOutbox(): Promise<OutboxItem[]> {
  await initializeOfflineDatabase();
  return enqueueDbOperation(async () => {
    const database = await getDatabase();
    const items = await database.getAllAsync<{
      id: number;
      operation_id: string;
      user_id: string;
      type: OutboxOperationType;
      payload_json: string;
      created_at_utc: string;
      status: OutboxStatus;
      attempt_count: number;
      last_error: string | null;
      server_response_json: string | null;
    }>(
      `SELECT id, operation_id, user_id, type, payload_json, created_at_utc,
              status, attempt_count, last_error, server_response_json
       FROM work_outbox
       ORDER BY id ASC`,
    );
    return items.map((item) => ({
      id: item.id,
      operationId: item.operation_id,
      userId: item.user_id,
      type: item.type,
      payloadJson: item.payload_json,
      createdAtUtc: item.created_at_utc,
      status: item.status,
      attemptCount: item.attempt_count,
      lastError: item.last_error,
      serverResponseJson: item.server_response_json,
    }));
  });
}

export async function updateOutboxItem(
  operationId: string,
  status: OutboxStatus,
  lastError: string | null,
  serverResponseJson: string | null = null,
): Promise<void> {
  await initializeOfflineDatabase();
  await enqueueDbOperation(async () => {
    const database = await getDatabase();
    await database.runAsync(
      `UPDATE work_outbox
       SET status = ?, last_error = ?, server_response_json = ?,
           attempt_count = attempt_count + 1
       WHERE operation_id = ?`,
      [status, lastError, serverResponseJson, operationId],
    );
  });
}

export async function resetAuthFailedOutboxItems(userId: string): Promise<void> {
  await initializeOfflineDatabase();
  await enqueueDbOperation(async () => {
    const database = await getDatabase();
    await database.runAsync(
      `UPDATE work_outbox
       SET status = 'pendente', last_error = NULL
       WHERE user_id = ?
         AND status = 'precisa_atencao'
         AND last_error = ?`,
      [userId, AUTH_REQUIRED_OUTBOX_ERROR],
    );
  });
}

export async function retryOutboxItem(
  operationId: string,
  userId: string,
): Promise<void> {
  await initializeOfflineDatabase();
  await enqueueDbOperation(async () => {
    const database = await getDatabase();
    await database.runAsync(
      `UPDATE work_outbox
       SET status = 'pendente', last_error = NULL
       WHERE operation_id = ?
         AND user_id = ?
         AND status = 'precisa_atencao'`,
      [operationId, userId],
    );
  });
}

export async function resolveOutboxItem(
  operationId: string,
  userId: string,
): Promise<void> {
  await initializeOfflineDatabase();
  await enqueueDbOperation(async () => {
    const database = await getDatabase();
    await database.runAsync(
      `UPDATE work_outbox
       SET status = 'resolvida'
       WHERE operation_id = ?
         AND user_id = ?
         AND status = 'precisa_atencao'`,
      [operationId, userId],
    );
  });
}

export async function createDraftOrder(
  user: AuthenticatedUser,
  tableId: string,
  payload: Record<string, unknown>,
): Promise<DraftOrder> {
  await initializeOfflineDatabase();
  return enqueueDbOperation(async () => {
    const database = await getDatabase();
    const createdAtUtc = new Date().toISOString();
    const result = await database.runAsync(
      `INSERT INTO draft_orders
       (user_id, table_id, payload_json, created_at_utc)
       VALUES (?, ?, ?, ?)`,
      [user.id, tableId, JSON.stringify(payload), createdAtUtc],
    );
    return {
      id: result.lastInsertRowId,
      userId: user.id,
      tableId,
      payloadJson: JSON.stringify(payload),
      createdAtUtc,
    };
  });
}

export async function listDraftOrders(userId: string): Promise<DraftOrder[]> {
  await initializeOfflineDatabase();
  return enqueueDbOperation(async () => {
    const database = await getDatabase();
    return database.getAllAsync<DraftOrder>(
      `SELECT id, user_id AS userId, table_id AS tableId,
              payload_json AS payloadJson, created_at_utc AS createdAtUtc
       FROM draft_orders
       WHERE user_id = ?
       ORDER BY id ASC`,
      [userId],
    );
  });
}
