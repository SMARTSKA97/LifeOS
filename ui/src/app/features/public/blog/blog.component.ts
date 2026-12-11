import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AuthService,
  type BlogComment,
  type BlogPostDetail,
  type BlogPostSummary
} from '../../../core/services/auth.service';
import { RevealDirective, SpotlightDirective } from '../../../shared/directives/reveal.directive';

export interface ArticleBlock {
  type: 'h2' | 'h3' | 'p' | 'ul';
  text?: string;
  items?: string[];
}

export interface InlineRun {
  kind: 'text' | 'bold' | 'code';
  text: string;
}

@Component({
  selector: 'lifeos-blog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, RevealDirective, SpotlightDirective],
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

  blocks(markdown: string): ArticleBlock[] {
    const rawBlocks = markdown
      .split(/\n{2,}/)
      .map(b => b.trim())
      .filter(Boolean);

    return rawBlocks.map(block => {
      if (block.startsWith('### ')) {
        return { type: 'h3', text: block.slice(4).trim() };
      }
      if (block.startsWith('## ')) {
        return { type: 'h2', text: block.slice(3).trim() };
      }
      const lines = block.split('\n').map(l => l.trim());
      if (lines.every(l => l.startsWith('- '))) {
        return { type: 'ul', items: lines.map(l => l.slice(2).trim()) };
      }
      return { type: 'p', text: block };
    });
  }

  inlineRuns(text: string): InlineRun[] {
    const runs: InlineRun[] = [];
    const regex = /(\*\*[^*]+\*\*|`[^`]+`)/g;
    let last = 0;
    for (const match of text.matchAll(regex)) {
      const idx = match.index ?? 0;
      if (idx > last) runs.push({ kind: 'text', text: text.slice(last, idx) });
      const token = match[0];
      if (token.startsWith('**')) {
        runs.push({ kind: 'bold', text: token.slice(2, -2) });
      } else {
        runs.push({ kind: 'code', text: token.slice(1, -1) });
      }
      last = idx + token.length;
    }
    if (last < text.length) runs.push({ kind: 'text', text: text.slice(last) });
    return runs;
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
