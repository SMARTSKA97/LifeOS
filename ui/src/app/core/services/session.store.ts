import { computed, inject, Injectable, signal } from '@angular/core';
import { catchError, finalize, map, Observable, of, shareReplay, tap } from 'rxjs';
import { AuthService, type OnboardedApp, type SessionUser } from './auth.service';

@Injectable({ providedIn: 'root' })
export class SessionStore {
  private readonly auth = inject(AuthService);

  private inFlightSession$: Observable<SessionUser | null> | null = null;
  private inFlightApps$: Observable<OnboardedApp[]> | null = null;

  readonly user = signal<SessionUser | null>(null);
  readonly apps = signal<OnboardedApp[]>([]);
  readonly loaded = signal(false);
  readonly signedIn = computed(() => this.user() !== null);
  readonly isAdmin = computed(() => this.user()?.roles?.includes('Admin') ?? false);
  readonly isLocked = computed(() => !!this.user()?.isLocked);

  loadSession(force = false): Observable<SessionUser | null> {
    if (!force && this.loaded()) {
      return of(this.user());
    }
    if (!force && this.inFlightSession$) {
      return this.inFlightSession$;
    }

    const req$ = this.auth.getSession().pipe(
      tap(session => {
        this.user.set(session);
        this.loaded.set(true);
      }),
      catchError(() => {
        this.user.set(null);
        this.loaded.set(true);
        return of(null);
      }),
      finalize(() => {
        this.inFlightSession$ = null;
      }),
      shareReplay(1)
    );
    this.inFlightSession$ = req$;
    return req$;
  }

  loadApps(force = false): Observable<OnboardedApp[]> {
    if (!force && this.apps().length > 0) {
      return of(this.apps());
    }
    if (!force && this.inFlightApps$) {
      return this.inFlightApps$;
    }

    const req$ = this.auth.getApps().pipe(
      map(res => res.apps),
      tap(apps => this.apps.set(apps)),
      catchError(() => of([] as OnboardedApp[])),
      finalize(() => {
        this.inFlightApps$ = null;
      }),
      shareReplay(1)
    );
    this.inFlightApps$ = req$;
    return req$;
  }

  setUserName(name: string): void {
    this.user.update(u => (u ? { ...u, name } : u));
  }

  clear(): void {
    this.user.set(null);
    this.loaded.set(true);
  }
}
