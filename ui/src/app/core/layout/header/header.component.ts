import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { portalOrigin } from '../../../../portal-origin';
import { publicNavigation } from '../../../../public-pages';
import { AuthService } from '../../services/auth.service';
import { ThemeService } from '../../services/theme.service';

@Component({
  selector: 'lifeos-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './header.component.html'
})
export class HeaderComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly theme = inject(ThemeService);
  readonly navigation = publicNavigation;
  readonly appsHref = portalOrigin ? `${portalOrigin}/apps` : null;
  readonly signedIn = signal(false);
  readonly isAdmin = signal(false);

  ngOnInit(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: session => {
          this.signedIn.set(true);
          this.isAdmin.set(!!session.roles?.includes('Admin'));
        },
        error: () => {
          this.signedIn.set(false);
          this.isAdmin.set(false);
        }
      });
  }

  signOut(): void {
    this.auth
      .logout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => location.replace('/login'),
        error: () => location.replace('/login')
      });
  }
}
