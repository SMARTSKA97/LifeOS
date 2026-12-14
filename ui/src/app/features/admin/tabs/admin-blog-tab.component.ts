import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService, type BlogPostDetail } from '../../../core/services/auth.service';
import { MarkdownViewerComponent } from '../../../shared/components/markdown-viewer/markdown-viewer.component';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-admin-blog-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, SpotlightDirective, MarkdownViewerComponent],
  template: `
    <article class="pub-tile" appSpotlight style="--tile:#10b981">
      <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div>
          <h2 class="pub-h3">Blog &amp; Changelog ({{ posts().length }})</h2>
          <p class="text-sm text-[var(--muted)]">Publish release notes and engineering updates across LifeOS.</p>
        </div>
        <button class="button button-primary" type="button" (click)="openNew()">
          <i class="pi pi-plus text-xs" aria-hidden="true"></i> New Post
        </button>
      </div>

      <div class="sessions-list">
        @for (p of pagedPosts(); track p.id) {
          <div class="pub-row">
            <span class="grow">
              <b>{{ p.title }}</b>
              <small>{{ p.tag }} · {{ p.isPublished ? 'Published' : 'Draft' }} · /blog/{{ p.slug }}</small>
            </span>
            <button class="button button-secondary" type="button" (click)="openEdit(p)">Edit</button>
            <button class="button button-secondary" type="button" (click)="remove(p.id)">Delete</button>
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

    @if (modalOpen()) {
      <div class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm" (click)="closeModal()">
        <div role="dialog" aria-modal="true"
          class="w-full max-w-5xl max-h-[92vh] overflow-y-auto rounded-2xl border border-[var(--line)] bg-[var(--surface)] p-6 shadow-2xl"
          (click)="$event.stopPropagation()">
          <div class="flex items-center justify-between gap-4 pb-3 mb-4 border-b border-[var(--line)]">
            <h3 class="text-lg font-bold text-[var(--text)]">{{ modalTitle() }}</h3>
            <button type="button" (click)="closeModal()" aria-label="Close modal" class="p-1.5 rounded-lg text-[var(--muted)] hover:text-[var(--text)] cursor-pointer">
              <i class="pi pi-times" aria-hidden="true"></i>
            </button>
          </div>

          <form [formGroup]="form" (ngSubmit)="save()" class="settings-form">
            <label>Title <input formControlName="title" placeholder="Release title"></label>
            <label>Slug (optional) <input formControlName="slug" placeholder="auto-generated-from-title"></label>
            <label>Tag <input formControlName="tag" placeholder="Platform / Release / Finplanner"></label>
            <label>Excerpt <input formControlName="excerpt" placeholder="Short summary"></label>
            <div style="grid-column:1 / -1">
              <div class="flex flex-wrap items-center justify-between gap-2 mb-2">
                <span class="text-sm font-semibold text-[var(--text)]">Markdown Content (supports GitHub Alerts, Mermaid, Images)</span>
                <div class="flex flex-wrap items-center gap-1.5">
                  <button type="button" class="button button-secondary" style="padding:4px 10px;font-size:12px" (click)="insertMermaid()">+ Mermaid</button>
                  <button type="button" class="button button-secondary" style="padding:4px 10px;font-size:12px" (click)="insertImage()">+ Image</button>
                  <button type="button" class="button" [class.button-primary]="editorMode() === 'write'" [class.button-secondary]="editorMode() !== 'write'" style="padding:4px 10px;font-size:12px" (click)="editorMode.set('write')">Write</button>
                  <button type="button" class="button" [class.button-primary]="editorMode() === 'split'" [class.button-secondary]="editorMode() !== 'split'" style="padding:4px 10px;font-size:12px" (click)="editorMode.set('split')">Split</button>
                  <button type="button" class="button" [class.button-primary]="editorMode() === 'preview'" [class.button-secondary]="editorMode() !== 'preview'" style="padding:4px 10px;font-size:12px" (click)="editorMode.set('preview')">Preview</button>
                </div>
              </div>
              <div [style.display]="editorMode() === 'split' ? 'grid' : 'block'" style="grid-template-columns:1fr 1fr;gap:14px;align-items:start">
                @if (editorMode() !== 'preview') {
                  <textarea
                    formControlName="contentMarkdown"
                    rows="14"
                    (input)="syncPreview()"
                    placeholder="## Heading&#10;&#10;Write your release notes with Markdown, Mermaid diagrams, and images..."
                    style="width:100%;font-family:ui-monospace,SFMono-Regular,Menlo,monospace;font-size:13px"></textarea>
                }
                @if (editorMode() !== 'write') {
                  <div class="rounded-xl border border-[var(--line)] bg-[var(--bg)] p-4 max-h-[380px] overflow-y-auto">
                    @if (previewMarkdown().trim()) {
                      <lifeos-markdown-viewer [markdown]="previewMarkdown()" />
                    } @else {
                      <p class="text-xs text-[var(--muted)]">Live Markdown, Mermaid, and image preview appears here.</p>
                    }
                  </div>
                }
              </div>
            </div>
            <label class="checkbox-row">
              <input type="checkbox" formControlName="isPublished"> Publish immediately
            </label>
            <div class="flex justify-end gap-2">
              <button class="button button-secondary" type="button" (click)="closeModal()">Cancel</button>
              <button class="button button-primary" type="submit">Save Post</button>
            </div>
          </form>
        </div>
      </div>
    }
  `
})
export class AdminBlogTabComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly notice = output<string>();
  readonly error = output<string>();

  readonly posts = signal<BlogPostDetail[]>([]);
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly modalOpen = signal(false);
  readonly modalTitle = signal('New Blog Post');
  readonly editorMode = signal<'write' | 'preview' | 'split'>('split');
  readonly previewMarkdown = signal('');

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.posts().length / this.pageSize)));
  readonly pagedPosts = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.posts().slice(start, start + this.pageSize);
  });

  readonly form = this.fb.nonNullable.group({
    id: [''],
    title: ['', [Validators.required, Validators.minLength(3)]],
    slug: [''],
    tag: ['Platform', [Validators.required]],
    excerpt: [''],
    contentMarkdown: ['', [Validators.required, Validators.minLength(10)]],
    isPublished: [true]
  });

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.auth.getAdminBlogs().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.posts.set(res.posts),
      error: () => {}
    });
  }

  openNew(): void {
    this.form.reset({
      id: '',
      title: '',
      slug: '',
      tag: 'Platform',
      excerpt: '',
      contentMarkdown: '',
      isPublished: true
    });
    this.previewMarkdown.set('');
    this.modalTitle.set('New Blog Post');
    this.modalOpen.set(true);
  }

  openEdit(post: BlogPostDetail): void {
    this.form.patchValue({
      id: post.id,
      title: post.title,
      slug: post.slug,
      tag: post.tag,
      excerpt: post.excerpt,
      contentMarkdown: post.contentMarkdown,
      isPublished: post.isPublished
    });
    this.previewMarkdown.set(post.contentMarkdown);
    this.modalTitle.set(`Edit ${post.title}`);
    this.modalOpen.set(true);
  }

  syncPreview(): void {
    this.previewMarkdown.set(this.form.controls.contentMarkdown.value);
  }

  insertMermaid(): void {
    this.insertSnippet('\n```mermaid\nflowchart LR\n  A[Start] --> B[End]\n```\n');
  }

  insertImage(): void {
    this.insertSnippet('\n![Diagram caption](https://placehold.co/800x400/0f172a/34d399?text=LifeOS)\n');
  }

  insertSnippet(snippet: string): void {
    const current = this.form.controls.contentMarkdown.value;
    const next = current ? `${current}${snippet}` : snippet.trimStart();
    this.form.controls.contentMarkdown.setValue(next);
    this.previewMarkdown.set(next);
  }

  closeModal(): void {
    this.modalOpen.set(false);
  }

  save(): void {
    if (this.form.invalid) return;
    this.notice.emit('');
    this.error.emit('');
    const raw = this.form.getRawValue();
    this.auth
      .upsertBlogPost({ ...raw, id: raw.id || null })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.notice.emit('Blog post saved.');
          this.closeModal();
          this.load();
        },
        error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not save blog post.')
      });
  }

  remove(id: string): void {
    this.auth.deleteBlogPost(id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.notice.emit('Post deleted.');
        this.load();
      }
    });
  }
}
