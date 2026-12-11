import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService, type FeedbackItem, type RoadmapPhaseView } from '../../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-roadmap',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './roadmap.component.html'
})
export class RoadmapComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly signedIn = signal(false);
  readonly phases = signal<RoadmapPhaseView[]>([]);
  readonly appFilter = signal('all');
  readonly statusFilter = signal('All');

  readonly appFilters = ['all', 'lifeos', 'finplanner', 'healthos'] as const;
  readonly statusFilters = ['All', 'Shipped', 'In Progress', 'Planned', 'Under Process'] as const;

  readonly filteredPhases = computed(() => {
    const app = this.appFilter();
    const status = this.statusFilter();

    return this.phases()
      .filter(p => app === 'all' || p.milestone.appId === app || p.linkedFeedback.some(f => f.appId === app))
      .map(p => ({
        milestone: p.milestone,
        linkedFeedback: p.linkedFeedback.filter(f => {
          const matchesApp = app === 'all' || f.appId === app;
          const matchesStatus = status === 'All' || f.status === status;
          return matchesApp && matchesStatus;
        })
      }))
      .filter(p => status === 'All' || p.milestone.status === status || p.linkedFeedback.length > 0);
  });

  readonly shippedPercent = computed(() => {
    const all = this.phases();
    if (all.length === 0) return 0;
    const shipped = all.filter(p => p.milestone.status === 'Shipped').length;
    return Math.round((shipped / all.length) * 100);
  });

  ngOnInit(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: () => this.signedIn.set(true), error: () => this.signedIn.set(false) });

    this.loadTimeline();
  }

  loadTimeline(): void {
    this.auth
      .getRoadmapTimeline()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.phases.set(res.phases);
          this.loading.set(false);
        },
        error: () => this.loading.set(false)
      });
  }

  upvote(item: FeedbackItem): void {
    if (!this.signedIn()) return;
    this.auth
      .toggleFeedbackVote(item.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: () => this.loadTimeline() });
  }
}
