import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, firstValueFrom, map } from 'rxjs';
import type { ApiError, ApiResponseEnvelope, EnvelopeMeta } from '@db/shared';

/** Typed error thrown by the envelope interceptor; funnels to the global error handler. */
export class ApiRequestError extends Error implements ApiError {
  readonly code: string;
  readonly details?: Record<string, string[]>;
  readonly status: number;
  readonly requestId?: string;

  constructor(error: ApiError, status: number, requestId?: string) {
    super(error.message);
    this.name = 'ApiRequestError';
    this.code = error.code;
    this.details = error.details;
    this.status = status;
    this.requestId = requestId;
  }
}

/** Wraps HttpClient with the envelope contract; returns unwrapped data + meta. */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  constructor(private http: HttpClient) {}

  async get<T>(url: string, params?: Record<string, string | number | boolean | undefined>): Promise<{ data: T; meta: EnvelopeMeta }> {
    return firstValueFrom(this.http.request<ApiResponseEnvelope<T>>('GET', url, { params: clean(params), responseType: 'json' })
      .pipe(map(res => unwrap(res))));
  }

  async post<T>(url: string, body?: unknown): Promise<{ data: T; meta: EnvelopeMeta }> {
    return firstValueFrom(this.http.post<ApiResponseEnvelope<T>>(url, body ?? {}).pipe(map(res => unwrap(res))));
  }

  async put<T>(url: string, body?: unknown): Promise<{ data: T; meta: EnvelopeMeta }> {
    return firstValueFrom(this.http.put<ApiResponseEnvelope<T>>(url, body ?? {}).pipe(map(res => unwrap(res))));
  }

  async patch<T>(url: string, body?: unknown): Promise<{ data: T; meta: EnvelopeMeta }> {
    return firstValueFrom(this.http.patch<ApiResponseEnvelope<T>>(url, body ?? {}).pipe(map(res => unwrap(res))));
  }

  async delete<T>(url: string): Promise<{ data: T; meta: EnvelopeMeta }> {
    return firstValueFrom(this.http.delete<ApiResponseEnvelope<T>>(url).pipe(map(res => unwrap(res))));
  }
}

function unwrap<T>(res: ApiResponseEnvelope<T> | null | undefined): { data: T; meta: EnvelopeMeta } {
  if (!res || res.success === false || res.error) {
    throw new ApiRequestError(res?.error ?? { code: 'INTERNAL', message: 'Unknown API failure' }, 0, res?.meta?.requestId);
  }
  return { data: res.data as T, meta: res.meta };
}

function clean(params?: Record<string, string | number | boolean | undefined>) {
  if (!params) return undefined;
  const out: Record<string, string> = {};
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== '') out[k] = String(v);
  }
  return out;
}
