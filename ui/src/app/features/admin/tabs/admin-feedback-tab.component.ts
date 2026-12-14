import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService, type FeedbackItem, type RoadmapMilestone } from '../../../core/services/auth.service';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-admin-feedback-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SpotlightDirective],
  template: `
    <article class="pub-tile" appSpotlight style="--tile:#38bdf8">
      <h2 class="pub-h3">Feedback Hub Triage ({{ items().length }})</h2>
      <p class="text-sm text-[var(--muted)] mb-4">Items marked <b>Under Process</b>, <b>Planned</b>, or <b>In Progress</b> automatically appear under matching Roadmap milestones.</p>

      <div class="sessions-list">
        @for (item of pagedItems(); track item.id) {
          <div class="pub-row">
            <span class="grow">
              <b>{{ item.title }}</b>
              <small>{{ item.appId }} · {{ item.category }} · {{ item.voteCount }} votes @if (item.targetRelease) { · Linked: {{ item.targetRelease }} }</small>
            </span>
            <select [value]="item.status" (change)="setStatus(item.id, $any($event.target).value, item.targetRelease)">
              <option value="Open">Open</option>
              <option value="Under Process">Under Process</option>
              <option value="Planned">Planned</option>
              <option value="In Progress">In Progress</option>
              <option value="Shipped">Shipped</option>
            </select>
            <select [value]="item.targetRelease || ''" (change)="setStatus(item.id, item.status, $any($event.target).value)">
              <option value="">Auto-assign milestone</option>
              @for (m of milestones(); track m.id) {
                <option [value]="m.releaseKey">{{ m.title }}</option>
              }
            </select>
          </div>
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
export class AdminFeedbackTabComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly notice = output<string>();

  readonly items = signal<FeedbackItem[]>([]);
  readonly milestones = signal<RoadmapMilestone[]>([]);
  readonly page = signal(1);
  readonly pageSize = 10;

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.items().length / this.pageSize)));
  readonly pagedItems = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.items().slice(start, start + this.pageSize);
  });

  ngOnInit(): void {
    this.load();
    this.auth.getRoadmapTimeline().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.milestones.set(res.phases.map(p => p.milestone)),
      error: () => {}
    });
  }

  private load(): void {
    this.auth.getFeedback('all', 'All').pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.items.set(res.items),
      error: () => {}
    });
  }

  setStatus(id: string, status: string, targetRelease?: string | null): void {
    this.auth.updateFeedbackStatus(id, status, targetRelease).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.notice.emit('Feedback status updated.');
        this.load();
      }
    });
  }
}
