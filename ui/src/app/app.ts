import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { FooterComponent } from './core/layout/footer/footer.component';
import { HeaderComponent } from './core/layout/header/header.component';
import { ThemeService } from './core/services/theme.service';

const AUTH_PATHS = new Set(['/login', '/register', '/forgot-password', '/reset-password']);

@Component({
  selector: 'lifeos-app',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, HeaderComponent, FooterComponent],
  templateUrl: './app.html'
})
export class AppComponent {
  private readonly router = inject(Router);
  readonly isAuthRoute = signal(AUTH_PATHS.has(location.pathname.replace(/\/+$/, '')));

  constructor() {
    inject(ThemeService);
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd)).subscribe(event => {
      const path = event.urlAfterRedirects.split('?')[0].replace(/\/+$/, '') || '/';
      this.isAuthRoute.set(AUTH_PATHS.has(path));
    });
  }
}
