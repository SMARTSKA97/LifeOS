import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { FooterComponent } from './core/layout/footer/footer.component';
import { HeaderComponent } from './core/layout/header/header.component';
import { AuthService } from './core/services/auth.service';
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
  private readonly destroyRef = inject(DestroyRef);

  readonly isAuthRoute = signal(AUTH_PATHS.has(location.pathname.replace(/\/+$/, '')));
  readonly isLocked = signal(false);

  constructor() {
    inject(ThemeService);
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
      this.auth
        .getSession()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: session => this.isLocked.set(!!session.isLocked),
          error: () => this.isLocked.set(false)
        });
    }
  }

  onUnlocked(): void {
    this.isLocked.set(false);
    location.reload();
  }
}
