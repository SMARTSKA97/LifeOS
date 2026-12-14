import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService, type OnboardedApp, type RoadmapMilestone } from '../../../core/services/auth.service';
import { DatePickerComponent } from '../../../shared/date-picker/date-picker.component';
import { SpotlightDirective } from '../../../shared/directives/reveal.directive';

@Component({
  selector: 'lifeos-admin-roadmap-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, SpotlightDirective, DatePickerComponent],
  template: `
    <article class="pub-tile" appSpotlight style="--tile:#818cf8">
      <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
        <div>
          <h2 class="pub-h3">Roadmap Timeline Milestones ({{ milestones().length }})</h2>
          <p class="text-sm text-[var(--muted)]">Set target and shipped dates for upcoming and completed releases.</p>
        </div>
        <button class="button button-primary" type="button" (click)="openNew()">
          <i class="pi pi-plus text-xs" aria-hidden="true"></i> Add Milestone
        </button>
      </div>

      <div class="sessions-list">
        @for (m of pagedMilestones(); track m.id) {
          <div class="pub-row">
            <span class="grow">
              <b>{{ m.sortOrder }}. {{ m.title }} ({{ m.timeframe }})</b>
              <small>
                {{ m.appId }} · {{ m.status }} · key: {{ m.releaseKey }}
                @if (m.targetDate) { · Target: {{ m.targetDate }} }
                @if (m.shippedDate) { · Shipped: {{ m.shippedDate }} }
              </small>
            </span>
            <button class="button button-secondary" type="button" (click)="openEdit(m)">Edit</button>
            <button class="button button-secondary" type="button" (click)="remove(m.id)">Delete</button>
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
          class="w-full max-w-2xl max-h-[90vh] overflow-y-auto rounded-2xl border border-[var(--line)] bg-[var(--surface)] p-6 shadow-2xl"
          (click)="$event.stopPropagation()">
          <div class="flex items-center justify-between gap-4 pb-3 mb-4 border-b border-[var(--line)]">
            <h3 class="text-lg font-bold text-[var(--text)]">{{ modalTitle() }}</h3>
            <button type="button" (click)="closeModal()" aria-label="Close modal" class="p-1.5 rounded-lg text-[var(--muted)] hover:text-[var(--text)] cursor-pointer">
              <i class="pi pi-times" aria-hidden="true"></i>
            </button>
          </div>

          <form [formGroup]="form" (ngSubmit)="save()" class="settings-form" style="grid-template-columns:repeat(auto-fit,minmax(200px,1fr))">
            <label>Title <input formControlName="title" placeholder="e.g. HealthOS Launch"></label>
            <label>Timeframe <input formControlName="timeframe" placeholder="e.g. Q1 2027"></label>
            <label>
              App
              <select formControlName="appId">
                <option value="lifeos">lifeos</option>
                @for (a of apps(); track a.id) {
                  <option [value]="a.id">{{ a.id }}</option>
                }
              </select>
            </label>
            <label>
              Status
              <select formControlName="status">
                <option value="Shipped">Shipped</option>
                <option value="In Progress">In Progress</option>
                <option value="Planned">Planned</option>
                <option value="Under Process">Under Process</option>
              </select>
            </label>
            <label>Sort Order <input formControlName="sortOrder" type="number"></label>
            <div>
              <span class="block text-xs font-semibold mb-1.5">Target Date</span>
              <lifeos-date-picker
                inputId="milestone-target-date"
                formControlName="targetDate"
                [maxToday]="false"
                [defaultYear]="2027"
                placeholder="DD / MM / YYYY" />
            </div>
            <div>
              <span class="block text-xs font-semibold mb-1.5">Shipped Date</span>
              <lifeos-date-picker
                inputId="milestone-shipped-date"
                formControlName="shippedDate"
                [maxToday]="false"
                [defaultYear]="2026"
                placeholder="DD / MM / YYYY" />
            </div>
            <label style="grid-column:1 / -1">Summary <input formControlName="summary"></label>
            <div class="flex justify-end gap-2" style="grid-column:1 / -1">
              <button class="button button-secondary" type="button" (click)="closeModal()">Cancel</button>
              <button class="button button-primary" type="submit">Save Milestone</button>
            </div>
          </form>
        </div>
      </div>
    }
  `
})
export class AdminRoadmapTabComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  readonly notice = output<string>();
  readonly error = output<string>();

  readonly milestones = signal<RoadmapMilestone[]>([]);
  readonly apps = signal<OnboardedApp[]>([]);
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly modalOpen = signal(false);
  readonly modalTitle = signal('Add Roadmap Milestone');

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.milestones().length / this.pageSize)));
  readonly pagedMilestones = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.milestones().slice(start, start + this.pageSize);
  });

  readonly form = this.fb.nonNullable.group({
    id: [''],
    releaseKey: [''],
    title: ['', [Validators.required, Validators.minLength(3)]],
    timeframe: ['', [Validators.required]],
    appId: ['lifeos', [Validators.required]],
    summary: [''],
    status: ['Planned', [Validators.required]],
    sortOrder: [10],
    targetDate: [''],
    shippedDate: ['']
  });

  ngOnInit(): void {
    this.load();
    this.auth.getApps().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.apps.set(res.apps),
      error: () => {}
    });
  }

  private load(): void {
    this.auth.getRoadmapTimeline().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.milestones.set(res.phases.map(p => p.milestone)),
      error: () => {}
    });
  }

  openNew(): void {
    this.form.reset({
      id: '',
      releaseKey: '',
      title: '',
      timeframe: '',
      appId: 'lifeos',
      summary: '',
      status: 'Planned',
      sortOrder: 10,
      targetDate: '',
      shippedDate: ''
    });
    this.modalTitle.set('Add Roadmap Milestone');
    this.modalOpen.set(true);
  }

  openEdit(m: RoadmapMilestone): void {
    this.form.patchValue({
      id: m.id,
      releaseKey: m.releaseKey,
      title: m.title,
      timeframe: m.timeframe,
      appId: m.appId,
      summary: m.summary,
      status: m.status,
      sortOrder: m.sortOrder,
      targetDate: m.targetDate ?? '',
      shippedDate: m.shippedDate ?? ''
    });
    this.modalTitle.set(`Edit ${m.title}`);
    this.modalOpen.set(true);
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
      .upsertRoadmapMilestone({
        ...raw,
        id: raw.id || null,
        releaseKey: raw.releaseKey || null,
        sortOrder: Number(raw.sortOrder),
        targetDate: raw.targetDate || null,
        shippedDate: raw.shippedDate || null
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.notice.emit('Roadmap milestone saved.');
          this.closeModal();
          this.load();
        },
        error: (err: HttpErrorResponse) => this.error.emit(err.error?.error || 'Could not save milestone.')
      });
  }

  remove(id: string): void {
    this.auth.deleteRoadmapMilestone(id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.notice.emit('Roadmap milestone deleted.');
        this.load();
      }
    });
  }
}
