import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, finalize, throwError } from 'rxjs';
import { ApiRequestError } from './api';
import { LoadingService } from './loading.service';
import { AuthService } from './auth.service';

/** Attaches the stored JWT access token. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const token = auth.token();
  if (!token) return next(req);
  return next(req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
};

/** Unwraps ApiResponseEnvelope; throws typed ApiRequestError on failure; tracks loading. */
export const envelopeInterceptor: HttpInterceptorFn = (req, next) => {
  const loading = inject(LoadingService);
  loading.begin(req.url);
  return next(req).pipe(
    finalize(() => loading.end(req.url)),
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse) {
        const body = err.error as
          | { error?: { code: string; message: string; details?: Record<string, string[]> }; meta?: { requestId?: string } }
          | null;
        const apiError = body?.error ?? {
          code: err.status === 0 ? 'NETWORK' : String(err.status),
          message: err.status === 0 ? 'Network unreachable — check your connection.' : err.statusText || 'Request failed',
        };
        return throwError(() => new ApiRequestError(apiError, err.status, body?.meta?.requestId));
      }
      return throwError(() => err);
    }),
  );
};

/** One automatic retry on 502/503 only. */
export const retryInterceptor: HttpInterceptorFn = (req, next) =>
  next(req).pipe(
    catchError((err: unknown) => {
      if (err instanceof ApiRequestError && (err.status === 502 || err.status === 503)) {
        return next(req);
      }
      return throwError(() => err);
    }),
  );

/** Global progress indicator is driven by envelopeInterceptor; reserved for future metrics. */
export const loadingInterceptor: HttpInterceptorFn = (req, next) => next(req);
