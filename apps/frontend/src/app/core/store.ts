import { computed, signal } from '@angular/core';
import type { ApiError } from '@db/shared';

export type StoreStatus = 'idle' | 'loading' | 'ready' | 'error';

export interface StoreState<T> {
  status: StoreStatus;
  data: T | null;
  error: ApiError | null;
}

export interface Store<T> {
  readonly state: ReturnType<typeof signal<StoreState<T>>>['asReadonly'];
  readonly status: ReturnType<typeof computed<StoreStatus>>;
  readonly data: ReturnType<typeof computed<T | null>>;
  readonly error: ReturnType<typeof computed<ApiError | null>>;
  load(options?: { append?: boolean; page?: number }): Promise<void>;
  set(value: T): void;
  reset(): void;
}

/**
 * Signal-based store factory (ARCHITECTURE §5.2). `fetcher` receives the current
 * state (for page/cursor continuation) and returns the next snapshot of data.
 */
export function createStore<T>(
  fetcher: (current: StoreState<T>, options: { append?: boolean; page?: number }) => Promise<T>,
): Store<T> {
  const state = signal<StoreState<T>>({ status: 'idle', data: null, error: null });
  const status = computed(() => state().status);
  const data = computed(() => state().data);
  const error = computed(() => state().error);

  async function load(options?: { append?: boolean; page?: number }): Promise<void> {
    if (state().status === 'loading') return;
    state.set({ status: 'loading', data: state().data, error: null });
    try {
      const result = await fetcher(state(), options ?? {});
      const current = state().data;
      const merged = options?.append && Array.isArray(current) && Array.isArray(result)
        ? ([...current, ...result] as unknown as T)
        : result;
      state.set({ status: 'ready', data: merged, error: null });
    } catch (err) {
      state.set({ status: 'error', data: state().data, error: toApiError(err) });
      throw err;
    }
  }

  return {
    state: state.asReadonly(),
    status,
    data,
    error,
    load,
    set: value => state.set({ status: 'ready', data: value, error: null }),
    reset: () => state.set({ status: 'idle', data: null, error: null }),
  };
}

export function toApiError(err: unknown): ApiError {
  const anyErr = err as { code?: string; message?: string; details?: Record<string, string[]> };
  return {
    code: anyErr?.code ?? 'INTERNAL',
    message: anyErr?.message ?? 'Something went wrong.',
    details: anyErr?.details,
  };
}
