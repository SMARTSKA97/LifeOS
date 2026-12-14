import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService, type OnboardedApp, type SessionUser } from '../../core/services/auth.service';
import { RevealDirective } from '../../shared/directives/reveal.directive';
import { SettingsProfileTabComponent } from './tabs/settings-profile-tab.component';
import { SettingsSecurityTabComponent } from './tabs/settings-security-tab.component';
import { SettingsSessionsTabComponent } from './tabs/settings-sessions-tab.component';
import { SettingsVaultsTabComponent } from './tabs/settings-vaults-tab.component';

type SettingsTab = 'profile' | 'vaults' | 'security' | 'sessions';

@Component({
  selector: 'lifeos-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    RevealDirective,
    SettingsProfileTabComponent,
    SettingsVaultsTabComponent,
    SettingsSecurityTabComponent,
    SettingsSessionsTabComponent
  ],
  templateUrl: './settings.component.html'
})
export class SettingsComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly user = signal<SessionUser | null>(null);
  readonly apps = signal<OnboardedApp[]>([]);
  readonly activeTab = signal<SettingsTab>('profile');

  readonly message = signal('');
  readonly errorMessage = signal('');

  readonly tabs: ReadonlyArray<{ id: SettingsTab; label: string; icon: string }> = [
    { id: 'profile', label: 'Profile & Hub', icon: 'pi-user' },
    { id: 'vaults', label: 'App Vaults', icon: 'pi-key' },
    { id: 'security', label: 'Security & Lock', icon: 'pi-shield' },
    { id: 'sessions', label: 'Devices & Sessions', icon: 'pi-desktop' }
  ];

  ngOnInit(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: session => {
          this.user.set(session);
          this.loading.set(false);
          if (!session.isLocked) {
            this.auth
              .getApps()
              .pipe(takeUntilDestroyed(this.destroyRef))
              .subscribe({ next: res => this.apps.set(res.apps), error: () => {} });
          }
        },
        error: () => {
          this.user.set(null);
          this.loading.set(false);
        }
      });
  }

  selectTab(tab: SettingsTab): void {
    this.message.set('');
    this.errorMessage.set('');
    this.activeTab.set(tab);
  }

  onProfileUpdated(name: string): void {
    this.user.update(u => (u ? { ...u, name } : u));
  }
}
