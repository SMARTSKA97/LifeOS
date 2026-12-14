import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService, type FeedbackComment, type FeedbackItem, type OnboardedApp } from '../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-feedback',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './feedback.component.html'
})
export class FeedbackComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  readonly availableApps = signal<OnboardedApp[]>([]);
  readonly appFilters = computed(() => ['all', 'lifeos', ...this.availableApps().filter(a => a.id !== 'lifeos').map(a => a.id)]);
  readonly page = signal(1);
  readonly pageSize = 8;
  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.items().length / this.pageSize)));
  readonly pagedItems = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.items().slice(start, start + this.pageSize);
  });
  readonly statusFilters = ['All', 'Open', 'Planned', 'In Progress', 'Shipped'] as const;

  readonly selectedApp = signal<string>(this.route.snapshot.queryParamMap.get('app') ?? 'all');
  readonly selectedStatus = signal<string>('All');
  readonly items = signal<FeedbackItem[]>([]);
  readonly loading = signal(true);
  readonly signedIn = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');
  readonly activeItemId = signal<string | null>(null);
  readonly comments = signal<FeedbackComment[]>([]);

  readonly form = this.fb.nonNullable.group({
    appId: ['lifeos', [Validators.required]],
    category: ['Feature', [Validators.required]],
    title: ['', [Validators.required, Validators.minLength(4), Validators.maxLength(160)]],
    description: ['', [Validators.required, Validators.minLength(10), Validators.maxLength(4000)]]
  });

  readonly commentForm = this.fb.nonNullable.group({
    body: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(2000)]]
  });

  ngOnInit(): void {
    this.auth
      .getApps()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => this.availableApps.set(res.apps),
        error: () => {}
      });

    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.signedIn.set(true),
        error: () => this.signedIn.set(false)
      });
    this.loadItems();
  }

  loadItems(): void {
    this.loading.set(true);
    this.auth
      .getFeedback(this.selectedApp(), this.selectedStatus())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.items.set(res.items);
          this.loading.set(false);
        },
        error: () => this.loading.set(false)
      });
  }

  setAppFilter(app: string): void {
    this.selectedApp.set(app);
    this.page.set(1);
    this.loadItems();
  }

  setStatusFilter(status: string): void {
    this.selectedStatus.set(status);
    this.page.set(1);
    this.loadItems();
  }

  appLabel(id: string): string {
    if (id === 'lifeos') return 'LifeOS Hub';
    return this.availableApps().find(a => a.id === id)?.displayName ?? id;
  }

  submitFeedback(): void {
    if (this.submitting()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set('');
    this.auth
      .createFeedback(this.form.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.form.reset({ appId: 'lifeos', category: 'Feature', title: '', description: '' });
          this.loadItems();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.errorMessage.set(err.error?.error || 'Could not submit feedback. Please sign in first.');
        }
      });
  }

  toggleVote(item: FeedbackItem): void {
    if (!this.signedIn()) {
      this.errorMessage.set('Sign in to upvote feedback.');
      return;
    }
    this.auth
      .toggleFeedbackVote(item.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.loadItems()
      });
  }

  openComments(itemId: string): void {
    if (this.activeItemId() === itemId) {
      this.activeItemId.set(null);
      return;
    }
    this.activeItemId.set(itemId);
    this.auth
      .getFeedbackComments(itemId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.comments.set(res.comments) });
  }

  addComment(itemId: string): void {
    if (this.commentForm.invalid) return;
    this.auth
      .addFeedbackComment(itemId, this.commentForm.controls.body.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: comment => {
          this.comments.update(list => [...list, comment]);
          this.commentForm.reset();
          this.loadItems();
        }
      });
  }
}
