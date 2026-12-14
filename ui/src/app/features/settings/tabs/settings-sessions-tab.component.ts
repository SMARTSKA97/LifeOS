import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService, type UserSessionInfo } from '../../../core/services/auth.service';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-settings-sessions-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SpotlightDirective],
  template: `
    <article class="pub-tile" appSpotlight style="--tile:#14b8a6">
      <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div>
          <h2 class="pub-h3">Active Devices &amp; Sessions ({{ sessions().length }})</h2>
          <p class="text-sm text-[var(--muted)]">Revoking a device triggers OIDC back-channel logout across connected apps.</p>
        </div>
        <button class="button button-secondary" type="button" (click)="revokeOthers()">
          <i class="pi pi-sign-out text-xs" aria-hidden="true"></i> Sign out other devices
        </button>
      </div>

      <div class="sessions-list">
        @for (s of pagedSessions(); track s.sessionId) {
          <div class="pub-row">
            <span class="grow">
              <b>{{ s.device }} @if (s.isCurrent) { <span class="status is-available">Current</span> }</b>
              <small>IP: {{ s.ipAddress }} · Last active: {{ s.lastActiveUtc }}</small>
            </span>
            @if (!s.isCurrent) {
              <button class="button button-secondary" type="button" (click)="revokeSession(s.sessionId)">Revoke</button>
            }
          </div>
        } @empty {
          <p class="field-hint">No tracked sessions yet.</p>
        }
      </div>

      @if (totalPages() > 1) {
        <div class="flex items-center justify-between mt-4 text-xs text-[var(--muted)]">
          <span>Page {{ page() }} of {{ totalPages() }}</span>
          <div class="flex gap-2">
            <button class="button button-secondary" type="button" [disabled]="page() <= 1" (click)="page.set(page() - 1)">Prev</button>
            <button class="button button-secondary" type="button" [disabled]="page() >= totalPages()" (click)="page.set(page() + 1)">Next</button>
          </div>
        </div>
      }
    </article>
  `
})
export class SettingsSessionsTabComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly notice = output<string>();

  readonly sessions = signal<UserSessionInfo[]>([]);
  readonly page = signal(1);
  readonly pageSize = 8;
  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.sessions().length / this.pageSize)));
  readonly pagedSessions = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.sessions().slice(start, start + this.pageSize);
  });

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.auth.getSessions().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.sessions.set(res.sessions),
      error: () => {}
    });
  }

  revokeSession(sessionId: string): void {
    this.auth.revokeSession(sessionId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.notice.emit('Device session revoked.');
        this.load();
      }
    });
  }

  revokeOthers(): void {
    this.auth.revokeOtherSessions().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => {
        this.notice.emit(`Signed out ${res.revoked} other device(s).`);
        this.load();
      }
    });
  }
}
