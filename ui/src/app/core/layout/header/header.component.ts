import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { portalOrigin } from '../../../../portal-origin';
import { publicNavigation } from '../../../../public-pages';
import { AuthService } from '../../services/auth.service';
import { SessionStore } from '../../services/session.store';
import { ThemeService } from '../../services/theme.service';

@Component({
  selector: 'lifeos-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './header.component.html'
})
export class HeaderComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly sessionStore = inject(SessionStore);
  private readonly destroyRef = inject(DestroyRef);

  readonly theme = inject(ThemeService);
  readonly navigation = publicNavigation;
  readonly appsHref = portalOrigin ? `${portalOrigin}/apps` : null;
  readonly signedIn = this.sessionStore.signedIn;
  readonly isAdmin = this.sessionStore.isAdmin;

  ngOnInit(): void {
    this.sessionStore.loadSession().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
  }

  signOut(): void {
    this.auth
      .logout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.sessionStore.clear();
          location.replace('/login');
        },
        error: () => {
          this.sessionStore.clear();
          location.replace('/login');
        }
      });
  }
}
