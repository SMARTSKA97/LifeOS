import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AuthService,
  type BlogComment,
  type BlogPostDetail,
  type BlogPostSummary
} from '../../../core/services/auth.service';
import { MarkdownViewerComponent } from '../../../shared/components/markdown-viewer/markdown-viewer.component';
import { RevealDirective, SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-blog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, RevealDirective, SpotlightDirective, MarkdownViewerComponent],
  templateUrl: './blog.component.html'
})
export class BlogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  readonly slug = signal<string | null>(null);
  readonly loading = signal(true);
  readonly posts = signal<BlogPostSummary[]>([]);
  readonly activePost = signal<BlogPostDetail | null>(null);
  readonly comments = signal<BlogComment[]>([]);
  readonly signedIn = signal(false);
  readonly selectedTag = signal('All');
  readonly tags = ['All', 'Platform', 'Trust & SSO', 'Finplanner', 'HealthOS'] as const;
  readonly page = signal(1);
  readonly pageSize = 6;
  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.posts().length / this.pageSize)));
  readonly pagedPosts = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.posts().slice(start, start + this.pageSize);
  });

  readonly commentForm = this.fb.nonNullable.group({
    body: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(2000)]]
  });

  ngOnInit(): void {
    this.auth
      .getSession()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: () => this.signedIn.set(true), error: () => this.signedIn.set(false) });

    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const s = params.get('slug');
      this.slug.set(s);
      if (s) {
        this.loadPost(s);
      } else {
        this.activePost.set(null);
        this.loadList();
      }
    });
  }

  loadList(search?: string): void {
    this.page.set(1);
    this.loading.set(true);
    this.auth
      .getPublishedBlogs(search, this.selectedTag())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.posts.set(res.posts);
          this.loading.set(false);
        },
        error: () => this.loading.set(false)
      });
  }

  filterTag(tag: string): void {
    this.selectedTag.set(tag);
    this.page.set(1);
    this.loadList();
  }

  private loadPost(slug: string): void {
    this.loading.set(true);
    this.auth
      .getBlogBySlug(slug)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: post => {
          this.activePost.set(post);
          this.loading.set(false);
          this.auth
            .getBlogComments(slug)
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({ next: res => this.comments.set(res.comments) });
        },
        error: () => {
          this.activePost.set(null);
          this.loading.set(false);
        }
      });
  }

  readMinutes(markdown: string): number {
    const words = markdown.trim().split(/\s+/).filter(Boolean).length;
    return Math.max(1, Math.ceil(words / 180));
  }

  submitComment(): void {
    const s = this.slug();
    if (!s || this.commentForm.invalid) return;
    this.auth
      .addBlogComment(s, this.commentForm.controls.body.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: comment => {
          this.comments.update(list => [...list, comment]);
          this.commentForm.reset();
        }
      });
  }
}
