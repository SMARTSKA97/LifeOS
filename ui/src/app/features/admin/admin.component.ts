import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService, type SessionUser } from '../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../shared/directives/reveal.directive';
import { AdminAppsTabComponent } from './tabs/admin-apps-tab.component';
import { AdminBlogTabComponent } from './tabs/admin-blog-tab.component';
import { AdminFeedbackTabComponent } from './tabs/admin-feedback-tab.component';
import { AdminRoadmapTabComponent } from './tabs/admin-roadmap-tab.component';
import { AdminUsersTabComponent } from './tabs/admin-users-tab.component';

type AdminTab = 'apps' | 'roadmap' | 'feedback' | 'blog' | 'users';

@Component({
  selector: 'lifeos-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    RevealDirective,
    SpotlightDirective,
    AdminAppsTabComponent,
    AdminRoadmapTabComponent,
    AdminFeedbackTabComponent,
    AdminBlogTabComponent,
    AdminUsersTabComponent
  ],
  templateUrl: './admin.component.html'
})
export class AdminComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly user = signal<SessionUser | null>(null);
  readonly isAdmin = computed(() => this.user()?.roles?.includes('Admin') ?? false);
  readonly activeTab = signal<AdminTab>('apps');

  readonly message = signal('');
  readonly errorMessage = signal('');

  readonly tabs: ReadonlyArray<{ id: AdminTab; label: string; icon: string }> = [
    { id: 'apps', label: 'Applications', icon: 'pi-th-large' },
    { id: 'roadmap', label: 'Roadmap', icon: 'pi-map' },
    { id: 'feedback', label: 'Feedback', icon: 'pi-comments' },
    { id: 'blog', label: 'Blog', icon: 'pi-book' },
    { id: 'users', label: 'Users & Roles', icon: 'pi-users' }
  ];

  readonly bootstrapForm = this.fb.nonNullable.group({
    secretKey: ['', [Validators.required]]
  });

  ngOnInit(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: session => {
          this.user.set(session);
          this.loading.set(false);
        },
        error: () => {
          this.user.set(null);
          this.loading.set(false);
        }
      });
  }

  selectTab(tab: AdminTab): void {
    this.message.set('');
    this.errorMessage.set('');
    this.activeTab.set(tab);
  }

  bootstrap(): void {
    if (this.bootstrapForm.invalid) return;
    this.message.set('');
    this.errorMessage.set('');
    this.auth
      .bootstrapAdmin(this.bootstrapForm.controls.secretKey.value)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.user.update(u => (u ? { ...u, roles: res.roles } : u));
          this.message.set(res.message);
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Bootstrap failed.')
      });
  }
}
