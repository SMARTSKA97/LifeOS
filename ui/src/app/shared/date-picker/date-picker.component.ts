import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  forwardRef,
  HostListener,
  inject,
  input,
  signal,
  computed
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

type PickerView = 'days' | 'months' | 'years';

interface DayCell {
  iso: string;
  day: number;
  inMonth: boolean;
  isToday: boolean;
  disabled: boolean;
}

const MONTH_NAMES = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'
] as const;

const MONTH_SHORT = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'
] as const;

const WEEKDAYS = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'] as const;

/**
 * Modern Tailwind-styled date picker with day/month/year popover views and direct text entry.
 * Outputs and accepts ISO `YYYY-MM-DD` strings via Angular Reactive Forms (`ControlValueAccessor`).
 */
@Component({
  selector: 'lifeos-date-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: [`
    .dp-input {
      margin-top: 0;
      border: 0;
      background: transparent;
      box-shadow: none;
    }
    .dp-input:focus {
      outline: none;
    }
  `],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => DatePickerComponent),
      multi: true
    }
  ],
  template: `
    <div class="relative w-full">
      <div
        class="flex items-center w-full rounded-xl border bg-[var(--canvas)] transition-colors"
        [class.border-[var(--accent)]]="open()"
        [class.ring-2]="open()"
        [class.ring-[color-mix(in_srgb,var(--accent)_22%,transparent)]]="open()"
        [class.border-[var(--line)]]="!open()"
        [class.opacity-60]="disabled()">
        <input
          type="text"
          [id]="inputId()"
          [value]="inputText()"
          [placeholder]="placeholder()"
          [disabled]="disabled()"
          [attr.aria-label]="ariaLabel()"
          (input)="onTextInput($event)"
          (blur)="onInputBlur()"
          (focus)="openPopover()"
          (keydown.enter)="$event.preventDefault(); onInputBlur(); closePopover()"
          autocomplete="bday"
          inputmode="numeric"
          class="dp-input w-full bg-transparent px-3.5 py-2.5 text-sm font-medium text-[var(--text)] placeholder:text-[var(--muted)] focus:outline-none">
        @if (value() && !disabled()) {
          <button
            type="button"
            aria-label="Clear date"
            (click)="clear($event)"
            class="px-1.5 text-[var(--muted)] hover:text-[var(--text)] transition-colors cursor-pointer">
            <i class="pi pi-times text-xs" aria-hidden="true"></i>
          </button>
        }
        <button
          type="button"
          [disabled]="disabled()"
          [attr.aria-expanded]="open()"
          aria-label="Open calendar"
          (click)="togglePopover($event)"
          class="pr-3 pl-1.5 py-2.5 text-[var(--muted)] hover:text-[var(--accent)] transition-colors cursor-pointer">
          <i class="pi pi-calendar text-sm" aria-hidden="true"></i>
        </button>
      </div>

      @if (open()) {
        <div
          role="dialog"
          aria-label="Calendar"
          class="absolute left-0 right-0 sm:right-auto sm:w-80 mt-2 z-50 rounded-2xl border border-[var(--line)] bg-[var(--surface)] p-3.5 shadow-2xl">
          <!-- Header -->
          <div class="flex items-center justify-between gap-1 mb-3">
            <button
              type="button"
              (click)="stepPrev()"
              aria-label="Previous"
              class="w-8 h-8 flex items-center justify-center rounded-lg text-[var(--muted)] hover:text-[var(--text)] hover:bg-[var(--surface)] transition cursor-pointer">
              <i class="pi pi-chevron-left text-xs" aria-hidden="true"></i>
            </button>

            <div class="flex items-center gap-1">
              <button
                type="button"
                (click)="view.set(view() === 'months' ? 'days' : 'months')"
                class="px-2.5 py-1 rounded-lg text-sm font-semibold text-[var(--text)] hover:bg-[var(--surface)] transition cursor-pointer"
                [class.bg-[var(--surface)]]="view() === 'months'">
                {{ monthLabel() }}
              </button>
              <button
                type="button"
                (click)="view.set(view() === 'years' ? 'days' : 'years')"
                class="px-2.5 py-1 rounded-lg text-sm font-semibold text-[var(--text)] hover:bg-[var(--surface)] transition cursor-pointer"
                [class.bg-[var(--surface)]]="view() === 'years'">
                {{ viewYear() }}
              </button>
            </div>

            <button
              type="button"
              (click)="stepNext()"
              aria-label="Next"
              class="w-8 h-8 flex items-center justify-center rounded-lg text-[var(--muted)] hover:text-[var(--text)] hover:bg-[var(--surface)] transition cursor-pointer">
              <i class="pi pi-chevron-right text-xs" aria-hidden="true"></i>
            </button>
          </div>

          @if (view() === 'days') {
            <div class="grid grid-cols-7 gap-1 mb-1.5">
              @for (wd of weekdays; track wd) {
                <div class="text-center text-[11px] font-semibold uppercase tracking-wider text-[var(--muted)] py-1">
                  {{ wd }}
                </div>
              }
            </div>
            <div class="grid grid-cols-7 gap-1">
              @for (cell of dayCells(); track cell.iso) {
                <button
                  type="button"
                  [disabled]="cell.disabled"
                  (click)="selectDay(cell)"
                  class="h-9 rounded-lg text-xs font-medium transition flex items-center justify-center"
                  [class.cursor-pointer]="!cell.disabled"
                  [class.cursor-not-allowed]="cell.disabled"
                  [class.opacity-25]="cell.disabled"
                  [class.text-[var(--muted)]]="!cell.inMonth && value() !== cell.iso"
                  [class.text-[var(--text)]]="cell.inMonth && value() !== cell.iso && !cell.disabled"
                  [class.hover:bg-[var(--surface)]]="value() !== cell.iso && !cell.disabled"
                  [class.ring-1]="cell.isToday && value() !== cell.iso"
                  [class.ring-[var(--accent)]]="cell.isToday && value() !== cell.iso"
                  [class.bg-[var(--accent)]]="value() === cell.iso"
                  [class.text-[#04110b]]="value() === cell.iso"
                  [class.font-bold]="value() === cell.iso">
                  {{ cell.day }}
                </button>
              }
            </div>
          } @else if (view() === 'months') {
            <div class="grid grid-cols-3 gap-1.5 py-1">
              @for (m of monthShorts; track m; let idx = $index) {
                <button
                  type="button"
                  (click)="selectMonth(idx)"
                  class="py-2.5 rounded-xl text-xs font-semibold transition cursor-pointer"
                  [class.bg-[var(--accent)]]="viewMonth() === idx"
                  [class.text-[#04110b]]="viewMonth() === idx"
                  [class.text-[var(--text)]]="viewMonth() !== idx"
                  [class.hover:bg-[var(--surface)]]="viewMonth() !== idx">
                  {{ m }}
                </button>
              }
            </div>
          } @else {
            <div class="grid grid-cols-4 gap-1.5 py-1">
              @for (yr of yearGrid(); track yr) {
                <button
                  type="button"
                  [disabled]="yr > maxYear()"
                  (click)="selectYear(yr)"
                  class="py-2 rounded-xl text-xs font-semibold transition"
                  [class.cursor-pointer]="yr <= maxYear()"
                  [class.opacity-25]="yr > maxYear()"
                  [class.bg-[var(--accent)]]="viewYear() === yr"
                  [class.text-[#04110b]]="viewYear() === yr"
                  [class.text-[var(--text)]]="viewYear() !== yr && yr <= maxYear()"
                  [class.hover:bg-[var(--surface)]]="viewYear() !== yr && yr <= maxYear()">
                  {{ yr }}
                </button>
              }
            </div>
          }

          <div class="mt-3 pt-2.5 border-t border-[var(--line)] flex items-center justify-between text-xs">
            <span class="text-[var(--muted)]">Tip: type DD/MM/YYYY</span>
            <button
              type="button"
              (click)="closePopover()"
              class="px-2.5 py-1 rounded-lg font-semibold text-[var(--accent)] hover:bg-[var(--surface)] transition cursor-pointer">
              Done
            </button>
          </div>
        </div>
      }
    </div>
  `
})
export class DatePickerComponent implements ControlValueAccessor {
  private readonly host = inject(ElementRef<HTMLElement>);

  readonly inputId = input<string>('lifeos-dob');
  readonly ariaLabel = input<string>('Date of birth');
  readonly placeholder = input<string>('DD / MM / YYYY');
  readonly maxToday = input<boolean>(true);
  readonly defaultYear = input<number>(1997);

  readonly weekdays = WEEKDAYS;
  readonly monthShorts = MONTH_SHORT;

  readonly value = signal<string>('');
  readonly inputText = signal<string>('');
  readonly open = signal<boolean>(false);
  readonly disabled = signal<boolean>(false);
  readonly view = signal<PickerView>('days');
  readonly viewYear = signal<number>(1997);
  readonly viewMonth = signal<number>(0);
  readonly yearPageStart = signal<number>(1990);

  readonly todayIso = toIso(new Date());
  readonly maxYear = computed(() => (this.maxToday() ? new Date().getFullYear() : 2100));
  readonly monthLabel = computed(() => MONTH_NAMES[this.viewMonth()]);

  readonly yearGrid = computed(() => {
    const start = this.yearPageStart();
    return Array.from({ length: 16 }, (_, i) => start + i);
  });

  readonly dayCells = computed<DayCell[]>(() => {
    const year = this.viewYear();
    const month = this.viewMonth();
    const firstDay = new Date(year, month, 1).getDay();
    const daysInMonth = new Date(year, month + 1, 0).getDate();
    const daysInPrevMonth = new Date(year, month, 0).getDate();
    const max = this.maxToday() ? this.todayIso : '9999-12-31';

    const cells: DayCell[] = [];

    for (let i = firstDay - 1; i >= 0; i--) {
      const d = daysInPrevMonth - i;
      const dt = new Date(year, month - 1, d);
      const iso = toIso(dt);
      cells.push({
        iso,
        day: d,
        inMonth: false,
        isToday: iso === this.todayIso,
        disabled: iso > max || dt.getFullYear() < 1900
      });
    }

    for (let d = 1; d <= daysInMonth; d++) {
      const dt = new Date(year, month, d);
      const iso = toIso(dt);
      cells.push({
        iso,
        day: d,
        inMonth: true,
        isToday: iso === this.todayIso,
        disabled: iso > max
      });
    }

    const remaining = 42 - cells.length;
    for (let d = 1; d <= remaining; d++) {
      const dt = new Date(year, month + 1, d);
      const iso = toIso(dt);
      cells.push({
        iso,
        day: d,
        inMonth: false,
        isToday: iso === this.todayIso,
        disabled: iso > max
      });
    }

    return cells;
  });

  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) {
      this.closePopover();
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.open()) {
      this.closePopover();
    }
  }

  writeValue(val: string | null): void {
    const clean = (val ?? '').trim();
    if (/^\d{4}-\d{2}-\d{2}$/.test(clean)) {
      this.value.set(clean);
      this.inputText.set(formatDisplay(clean));
      const [y, m] = clean.split('-').map(Number);
      this.viewYear.set(y);
      this.viewMonth.set(m - 1);
      this.yearPageStart.set(Math.floor(y / 16) * 16);
    } else {
      this.value.set('');
      this.inputText.set('');
      const dy = this.defaultYear();
      this.viewYear.set(dy);
      this.yearPageStart.set(Math.floor(dy / 16) * 16);
    }
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  openPopover(): void {
    if (this.disabled()) return;
    this.open.set(true);
  }

  togglePopover(event: MouseEvent): void {
    event.stopPropagation();
    if (this.disabled()) return;
    this.open.update(v => !v);
    if (!this.open()) {
      this.onTouched();
    }
  }

  closePopover(): void {
    this.open.set(false);
    this.view.set('days');
    this.onTouched();
  }

  clear(event: MouseEvent): void {
    event.stopPropagation();
    this.value.set('');
    this.inputText.set('');
    this.onChange('');
    this.onTouched();
  }

  stepPrev(): void {
    if (this.view() === 'years') {
      this.yearPageStart.update(y => Math.max(1900, y - 16));
      return;
    }
    if (this.view() === 'months') {
      this.viewYear.update(y => Math.max(1900, y - 1));
      return;
    }
    if (this.viewMonth() === 0) {
      this.viewMonth.set(11);
      this.viewYear.update(y => Math.max(1900, y - 1));
    } else {
      this.viewMonth.update(m => m - 1);
    }
  }

  stepNext(): void {
    if (this.view() === 'years') {
      this.yearPageStart.update(y => Math.min(this.maxYear(), y + 16));
      return;
    }
    if (this.view() === 'months') {
      this.viewYear.update(y => Math.min(this.maxYear(), y + 1));
      return;
    }
    if (this.viewMonth() === 11) {
      this.viewMonth.set(0);
      this.viewYear.update(y => Math.min(this.maxYear(), y + 1));
    } else {
      this.viewMonth.update(m => m + 1);
    }
  }

  selectDay(cell: DayCell): void {
    if (cell.disabled) return;
    this.commitIso(cell.iso);
    this.closePopover();
  }

  selectMonth(monthIndex: number): void {
    this.viewMonth.set(monthIndex);
    this.view.set('days');
  }

  selectYear(year: number): void {
    if (year > this.maxYear()) return;
    this.viewYear.set(year);
    this.view.set('months');
  }

  onTextInput(event: Event): void {
    const raw = (event.target as HTMLInputElement).value;
    this.inputText.set(raw);
    const parsed = parseUserDate(raw, this.maxToday() ? this.todayIso : '9999-12-31');
    if (parsed) {
      this.value.set(parsed);
      const [y, m] = parsed.split('-').map(Number);
      this.viewYear.set(y);
      this.viewMonth.set(m - 1);
      this.yearPageStart.set(Math.floor(y / 16) * 16);
      this.onChange(parsed);
    }
  }

  onInputBlur(): void {
    const raw = this.inputText().trim();
    if (!raw) {
      this.value.set('');
      this.onChange('');
      this.onTouched();
      return;
    }
    const parsed = parseUserDate(raw, this.maxToday() ? this.todayIso : '9999-12-31');
    if (parsed) {
      this.commitIso(parsed);
    } else {
      this.inputText.set(this.value() ? formatDisplay(this.value()) : '');
    }
    this.onTouched();
  }

  private commitIso(iso: string): void {
    this.value.set(iso);
    this.inputText.set(formatDisplay(iso));
    const [y, m] = iso.split('-').map(Number);
    this.viewYear.set(y);
    this.viewMonth.set(m - 1);
    this.yearPageStart.set(Math.floor(y / 16) * 16);
    this.onChange(iso);
  }
}

function toIso(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function formatDisplay(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  if (!y || !m || !d) return iso;
  return `${String(d).padStart(2, '0')} ${MONTH_SHORT[m - 1]} ${y}`;
}

function parseUserDate(raw: string, maxIso: string): string | null {
  const trimmed = raw.trim();
  let year = 0;
  let month = 0;
  let day = 0;

  const dmy = trimmed.match(/^(\d{1,2})[\/\-.](\d{1,2})[\/\-.](\d{4})$/);
  const ymd = trimmed.match(/^(\d{4})[\/\-.](\d{1,2})[\/\-.](\d{1,2})$/);

  if (dmy) {
    day = Number(dmy[1]);
    month = Number(dmy[2]);
    year = Number(dmy[3]);
  } else if (ymd) {
    year = Number(ymd[1]);
    month = Number(ymd[2]);
    day = Number(ymd[3]);
  } else {
    return null;
  }

  if (year < 1900 || month < 1 || month > 12 || day < 1 || day > 31) return null;
  const check = new Date(Date.UTC(year, month - 1, day));
  if (
    check.getUTCFullYear() !== year ||
    check.getUTCMonth() !== month - 1 ||
    check.getUTCDate() !== day
  ) {
    return null;
  }

  const iso = `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
  return iso <= maxIso ? iso : null;
}
