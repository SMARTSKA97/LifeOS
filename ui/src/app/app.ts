import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { FooterComponent } from './core/layout/footer/footer.component';
import { HeaderComponent } from './core/layout/header/header.component';
import { AuthService } from './core/services/auth.service';
import { SessionStore } from './core/services/session.store';
import { ThemeService } from './core/services/theme.service';
import { LockScreenComponent } from './shared/components/lock-screen/lock-screen.component';

const AUTH_PATHS = new Set(['/login', '/register', '/forgot-password', '/reset-password']);

@Component({
  selector: 'lifeos-app',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, HeaderComponent, FooterComponent, LockScreenComponent],
  templateUrl: './app.html'
})
export class AppComponent implements OnInit {
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  private readonly sessionStore = inject(SessionStore);
  private readonly destroyRef = inject(DestroyRef);

  readonly isAuthRoute = signal(AUTH_PATHS.has(location.pathname.replace(/\/+$/, '')));
  readonly isLocked = signal(false);
  private idleTimerId: ReturnType<typeof setTimeout> | null = null;
  private lockTimeoutMs = 0;
  private hasPasscode = false;

  constructor() {
    inject(ThemeService);
    this.destroyRef.onDestroy(() => this.clearIdleTimer());
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(event => {
        const path = event.urlAfterRedirects.split('?')[0].replace(/\/+$/, '') || '/';
        this.isAuthRoute.set(AUTH_PATHS.has(path));
      });
  }

  ngOnInit(): void {
    if (!this.isAuthRoute()) {
      this.sessionStore
        .loadSession()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: session => {
            if (!session) {
              this.isLocked.set(false);
              return;
            }
            this.isLocked.set(!!session.isLocked);
            this.hasPasscode = !!session.hasPasscode;
            if (!session.isLocked && this.hasPasscode) {
              this.initIdleLock();
            }
          }
        });
    }
  }

  private initIdleLock(): void {
    this.auth
      .getPreferences()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: prefs => {
          if (prefs.lockTimeoutMinutes > 0 && this.hasPasscode) {
            this.lockTimeoutMs = prefs.lockTimeoutMinutes * 60_000;
            this.resetIdleTimer();
            for (const evt of ['pointerdown', 'keydown', 'scroll']) {
              window.addEventListener(evt, this.onUserActivity, { passive: true });
            }
          }
        },
        error: () => {}
      });
  }

  private readonly onUserActivity = (): void => {
    if (!this.isLocked() && this.lockTimeoutMs > 0) {
      this.resetIdleTimer();
    }
  };

  private resetIdleTimer(): void {
    this.cancelPendingTimer();
    if (this.lockTimeoutMs <= 0) return;
    this.idleTimerId = setTimeout(() => {
      this.auth
        .lockSession()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => this.isLocked.set(true),
          error: () => {}
        });
    }, this.lockTimeoutMs);
  }

  private cancelPendingTimer(): void {
    if (this.idleTimerId !== null) {
      clearTimeout(this.idleTimerId);
      this.idleTimerId = null;
    }
  }

  private clearIdleTimer(): void {
    this.cancelPendingTimer();
    for (const evt of ['pointerdown', 'keydown', 'scroll']) {
      window.removeEventListener(evt, this.onUserActivity);
    }
  }

  onUnlocked(): void {
    this.isLocked.set(false);
    const params = new URLSearchParams(window.location.search);
    const returnUrl = params.get('returnUrl');
    if (returnUrl && returnUrl.startsWith('/connect/authorize') && !returnUrl.startsWith('//')) {
      window.location.href = returnUrl;
      return;
    }
    location.reload();
  }
}
