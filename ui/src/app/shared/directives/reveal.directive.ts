import { isPlatformBrowser } from '@angular/common';
import { Directive, ElementRef, OnDestroy, OnInit, PLATFORM_ID, inject, input } from '@angular/core';

/**
 * Scroll-reveal: adds `.is-in` when the element enters the viewport.
 */
@Directive({ selector: '[appReveal]', standalone: true })
export class RevealDirective implements OnInit, OnDestroy {
  private readonly el = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly platform = inject(PLATFORM_ID);
  readonly appReveal = input<number | string>('');
  private io?: IntersectionObserver;

  ngOnInit(): void {
    const node = this.el.nativeElement;
    node.classList.add('reveal');
    const delay = this.appReveal();
    if (delay !== '' && delay !== null) {
      node.style.setProperty('--reveal-delay', `${delay}ms`);
    }
    const reduced = typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (!isPlatformBrowser(this.platform) || reduced || typeof IntersectionObserver === 'undefined') {
      node.classList.add('is-in');
      return;
    }
    this.io = new IntersectionObserver(
      entries => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            node.classList.add('is-in');
            this.io?.disconnect();
          }
        }
      },
      { threshold: 0.12, rootMargin: '0px 0px -6% 0px' }
    );
    this.io.observe(node);
  }

  ngOnDestroy(): void {
    this.io?.disconnect();
  }
}

/**
 * Cursor-following spotlight glow for bento/feature cards.
 */
@Directive({ selector: '[appSpotlight]', standalone: true })
export class SpotlightDirective implements OnInit, OnDestroy {
  private readonly el = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly onMove = (event: PointerEvent) => {
    const rect = this.el.nativeElement.getBoundingClientRect();
    this.el.nativeElement.style.setProperty('--mx', `${event.clientX - rect.left}px`);
    this.el.nativeElement.style.setProperty('--my', `${event.clientY - rect.top}px`);
  };

  ngOnInit(): void {
    this.el.nativeElement.addEventListener('pointermove', this.onMove, { passive: true });
  }

  ngOnDestroy(): void {
    this.el.nativeElement.removeEventListener('pointermove', this.onMove);
  }
}
