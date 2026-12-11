import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { portalOrigin } from '../../../../portal-origin';
import { type Availability, publicPages } from '../../../../public-pages';
import { RevealDirective, SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-public-topic-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './public-topic-page.component.html'
})
export class PublicTopicPageComponent {
  private readonly route = inject(ActivatedRoute);
  readonly routePath = (this.route.snapshot.data['path'] as string) ?? '/features';
  readonly page = publicPages[this.routePath];
  readonly isRoadmap = this.routePath === '/roadmap';
  readonly appsHref = portalOrigin ? `${portalOrigin}/apps` : null;
  readonly roadmapFilters = ['All', 'Available', 'Coming Soon', 'Exploring'] as const;
  readonly roadmapFilter = signal<Availability | 'All'>('All');

  readonly topics = computed(() => {
    const filter = this.roadmapFilter();
    const list = this.page?.topics ?? [];
    return filter === 'All' ? list : list.filter(topic => topic.availability === filter);
  });

  toneColor(tone: 'mint' | 'sky' | 'violet' | 'amber'): string {
    switch (tone) {
      case 'mint':
        return '#10b981';
      case 'sky':
        return '#38bdf8';
      case 'violet':
        return '#818cf8';
      case 'amber':
        return '#f59e0b';
    }
  }
}
