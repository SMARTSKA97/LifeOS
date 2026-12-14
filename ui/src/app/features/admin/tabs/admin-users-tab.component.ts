import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService, type AdminUserSummary } from '../../../core/services/auth.service';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-admin-users-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, SpotlightDirective],
  template: `
    <article class="pub-tile" appSpotlight style="--tile:#f59e0b">
      <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div>
          <h2 class="pub-h3">Users &amp; Roles ({{ total() }})</h2>
          <p class="text-sm text-[var(--muted)]">Search accounts, promote Admins, or remove Admin access.</p>
        </div>
        <div class="flex gap-2">
          <input
            type="search"
            [value]="search()"
            (input)="search.set($any($event.target).value)"
            (keydown.enter)="loadPage(1)"
            placeholder="Search user or email"
            class="px-3 py-2 rounded-xl border border-[var(--line)] bg-[var(--canvas)] text-sm">
          <button class="button button-secondary" type="button" (click)="loadPage(1)">Search</button>
        </div>
      </div>

      <form [formGroup]="promoteForm" (ngSubmit)="promote()" class="comment-form mb-4">
        <input formControlName="identifier" placeholder="Username or email to promote">
        <button class="button button-primary" type="submit">Promote to Admin</button>
      </form>

      <div class="sessions-list">
        @for (u of users(); track u.id) {
          <div class="pub-row">
            <span class="grow">
              <b>{{ u.userName }}</b>
              <small>{{ u.email || 'no email' }} · Roles: {{ u.roles.join(', ') || 'User' }}</small>
            </span>
            @if (u.roles.includes('Admin')) {
              <button
                class="button button-secondary"
                type="button"
                [disabled]="u.id === currentUserId()"
                (click)="demote(u.id)">
                Demote
              </button>
            } @else {
              <button class="button button-primary" type="button" (click)="promote(u.userName)">Promote</button>
            }
          </div>
        }
      </div>

      @if (totalPages() > 1) {
        <div class="flex items-center justify-between mt-4 text-xs text-[var(--muted)]">
          <span>Page {{ page() }} of {{ totalPages() }}</span>
          <div class="flex gap-2">
            <button class="button button-secondary" type="button" [disabled]="page() <= 1" (click)="loadPage(page() - 1)">Prev</button>
            <button class="button button-secondary" type="button" [disabled]="page() >= totalPages()" (click)="loadPage(page() + 1)">Next</button>
          </div>
        </div>
      }
    </article>
  `
})
export class AdminUsersTabComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly currentUserId = input<string>('');
  readonly notice = output<string>();
  readonly error = output<string>();

  readonly users = signal<AdminUserSummary[]>([]);
  readonly page = signal(1);
  readonly total = signal(0);
  readonly search = signal('');
  readonly pageSize = 10;

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));

  readonly promoteForm = this.fb.nonNullable.group({
    identifier: ['', [Validators.required]]
  });

  ngOnInit(): void {
    this.loadPage(1);
  }

  loadPage(page: number): void {
    this.page.set(page);
    this.auth
      .getAdminUsers(page, this.pageSize, this.search())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.users.set(res.users);
          this.total.set(res.totalCount);
        },
        error: () => {}
      });
  }

  promote(identifier?: string): void {
    const id = (identifier ?? this.promoteForm.controls.identifier.value).trim();
    if (!id) return;
    this.notice.emit('');
    this.error.emit('');
    this.auth.promoteAdmin(id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => {
        this.notice.emit(res.message);
        this.promoteForm.reset();
        this.loadPage(this.page());
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not promote user.')
    });
  }

  demote(identifier: string): void {
    this.notice.emit('');
    this.error.emit('');
    this.auth.demoteAdmin(identifier).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => {
        this.notice.emit(res.message);
        this.loadPage(this.page());
      },
      error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not remove Admin role.')
    });
  }
}
