import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  AuthService,
  type AdminUserSummary,
  type BlogPostDetail,
  type FeedbackItem,
  type RoadmapMilestone,
  type SessionUser
} from '../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, RevealDirective, SpotlightDirective],
  templateUrl: './admin.component.html'
})
export class AdminComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly loading = signal(true);
  readonly user = signal<SessionUser | null>(null);
  readonly isAdmin = computed(() => this.user()?.roles?.includes('Admin') ?? false);
  readonly posts = signal<BlogPostDetail[]>([]);
  readonly feedbackItems = signal<FeedbackItem[]>([]);
  readonly milestones = signal<RoadmapMilestone[]>([]);
  readonly users = signal<AdminUserSummary[]>([]);
  readonly message = signal('');
  readonly errorMessage = signal('');

  readonly bootstrapForm = this.fb.nonNullable.group({
    secretKey: ['', [Validators.required]]
  });

  readonly promoteForm = this.fb.nonNullable.group({
    identifier: ['', [Validators.required]]
  });

  readonly blogForm = this.fb.nonNullable.group({
    id: [''],
    title: ['', [Validators.required, Validators.minLength(3)]],
    slug: [''],
    tag: ['Platform', [Validators.required]],
    excerpt: [''],
    contentMarkdown: ['', [Validators.required, Validators.minLength(10)]],
    isPublished: [true]
  });

  readonly milestoneForm = this.fb.nonNullable.group({
    id: [''],
    releaseKey: [''],
    title: ['', [Validators.required, Validators.minLength(3)]],
    timeframe: ['', [Validators.required]],
    appId: ['lifeos', [Validators.required]],
    summary: [''],
    status: ['Planned', [Validators.required]],
    sortOrder: [10]
  });

  ngOnInit(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: session => {
          this.user.set(session);
          this.loading.set(false);
          if (session.roles?.includes('Admin')) {
            this.loadAdminData();
          }
        },
        error: () => {
          this.user.set(null);
          this.loading.set(false);
        }
      });
  }

  private loadAdminData(): void {
    this.auth
      .getAdminBlogs()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.posts.set(res.posts), error: () => {} });
    this.auth
      .getFeedback('all', 'All')
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.feedbackItems.set(res.items), error: () => {} });
    this.auth
      .getAdminUsers()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.users.set(res.users), error: () => {} });
    this.auth
      .getRoadmapTimeline()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: res => this.milestones.set(res.phases.map(p => p.milestone)), error: () => {} });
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
          this.loadAdminData();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Bootstrap failed.')
      });
  }

  savePost(): void {
    if (this.blogForm.invalid) return;
    this.message.set('');
    this.errorMessage.set('');
    const raw = this.blogForm.getRawValue();
    this.auth
      .upsertBlogPost({ ...raw, id: raw.id || null })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Blog post saved.');
          this.blogForm.reset({ id: '', title: '', slug: '', tag: 'Platform', excerpt: '', contentMarkdown: '', isPublished: true });
          this.loadAdminData();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Could not save blog post.')
      });
  }

  editPost(post: BlogPostDetail): void {
    this.blogForm.patchValue({
      id: post.id,
      title: post.title,
      slug: post.slug,
      tag: post.tag,
      excerpt: post.excerpt,
      contentMarkdown: post.contentMarkdown,
      isPublished: post.isPublished
    });
  }

  deletePost(id: string): void {
    this.auth
      .deleteBlogPost(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Blog post deleted.');
          this.loadAdminData();
        }
      });
  }

  setFeedbackStatus(id: string, status: string, targetRelease?: string | null): void {
    this.auth
      .updateFeedbackStatus(id, status, targetRelease)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Feedback updated — roadmap timeline adjusted automatically.');
          this.loadAdminData();
        }
      });
  }

  saveMilestone(): void {
    if (this.milestoneForm.invalid) return;
    this.message.set('');
    this.errorMessage.set('');
    const raw = this.milestoneForm.getRawValue();
    this.auth
      .upsertRoadmapMilestone({
        ...raw,
        id: raw.id || null,
        releaseKey: raw.releaseKey || null,
        sortOrder: Number(raw.sortOrder)
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Roadmap milestone saved.');
          this.milestoneForm.reset({
            id: '',
            releaseKey: '',
            title: '',
            timeframe: '',
            appId: 'lifeos',
            summary: '',
            status: 'Planned',
            sortOrder: 10
          });
          this.loadAdminData();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Could not save milestone.')
      });
  }

  editMilestone(m: RoadmapMilestone): void {
    this.milestoneForm.patchValue({
      id: m.id,
      releaseKey: m.releaseKey,
      title: m.title,
      timeframe: m.timeframe,
      appId: m.appId,
      summary: m.summary,
      status: m.status,
      sortOrder: m.sortOrder
    });
  }

  deleteMilestone(id: string): void {
    this.auth
      .deleteRoadmapMilestone(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.message.set('Roadmap milestone deleted.');
          this.loadAdminData();
        }
      });
  }

  promote(): void {
    if (this.promoteForm.invalid) return;
    this.auth
      .promoteAdmin(this.promoteForm.controls.identifier.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.message.set(res.message);
          this.promoteForm.reset();
          this.loadAdminData();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.error || 'Could not promote user.')
      });
  }
}
