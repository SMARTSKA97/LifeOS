import {
  ChangeDetectionStrategy,
  Component,
  effect,
  ElementRef,
  inject,
  input,
  signal,
  viewChild
} from '@angular/core';
import { DomSanitizer, type SafeHtml } from '@angular/platform-browser';
import DOMPurify from 'dompurify';
import { marked } from 'marked';

let mermaidInitialized = false;

export function parseMarkdownWithAlerts(markdown: string): string {
  if (!markdown) return '';
  let rawHtml = marked.parse(markdown, { async: false }) as string;

  const alertMap: Record<string, { label: string; icon: string; border: string; bg: string }> = {
    NOTE: { label: 'Note', icon: 'pi pi-info-circle', border: '#38bdf8', bg: 'rgba(56,189,248,0.08)' },
    TIP: { label: 'Tip', icon: 'pi pi-lightbulb', border: '#10b981', bg: 'rgba(16,185,129,0.08)' },
    IMPORTANT: { label: 'Important', icon: 'pi pi-exclamation-circle', border: '#818cf8', bg: 'rgba(129,140,248,0.08)' },
    WARNING: { label: 'Warning', icon: 'pi pi-exclamation-triangle', border: '#f59e0b', bg: 'rgba(245,158,11,0.08)' },
    CAUTION: { label: 'Caution', icon: 'pi pi-shield', border: '#ef4444', bg: 'rgba(239,68,68,0.08)' }
  };

  rawHtml = rawHtml.replace(
    /<blockquote>\s*<p>\s*\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*(?:<br\s*\/?>|\n)?([\s\S]*?)<\/blockquote>/gi,
    (_match, type: string, content: string) => {
      const cfg = alertMap[type.toUpperCase()] ?? alertMap['NOTE'];
      let inner = content.trim();
      if (inner.endsWith('</p>')) inner = inner.slice(0, -4).trim();
      return `<div style="border-left:3px solid ${cfg.border};background:${cfg.bg};padding:12px 16px;border-radius:12px;margin:16px 0">
        <div style="display:flex;align-items:center;gap:8px;font-weight:700;margin-bottom:6px;color:${cfg.border}"><i class="${cfg.icon}"></i><span>${cfg.label}</span></div>
        <p style="margin:0">${inner}</p>
      </div>`;
    }
  );

  return DOMPurify.sanitize(rawHtml, {
    ADD_TAGS: ['i', 'span', 'details', 'summary', 'mark', 'kbd', 'sub', 'sup', 'img'],
    ADD_ATTR: ['target', 'class', 'style', 'src', 'alt', 'title', 'loading']
  });
}

@Component({
  selector: 'lifeos-markdown-viewer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: [`
    .md-body :where(img) {
      max-width: 100%;
      border-radius: 14px;
      border: 1px solid var(--line);
      margin: 14px 0;
    }
    .md-body :where(pre) {
      overflow-x: auto;
      padding: 14px;
      border-radius: 12px;
      border: 1px solid var(--line);
      background: var(--canvas);
      margin: 14px 0;
    }
    .md-body :where(a) {
      color: var(--accent);
      text-decoration: underline;
    }
  `],
  template: `
    <div #container class="md-body" [innerHTML]="safeHtml()"></div>

    @if (expandedSvg(); as svg) {
      <div class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/75 backdrop-blur-sm" (click)="expandedSvg.set('')">
        <div class="w-full max-w-5xl max-h-[90vh] overflow-auto rounded-2xl border border-[var(--line)] bg-[var(--surface)] p-6 shadow-2xl" (click)="$event.stopPropagation()">
          <div class="flex items-center justify-between mb-4 pb-2 border-b border-[var(--line)]">
            <span class="font-bold text-sm">Diagram Viewer</span>
            <button type="button" class="button button-secondary" (click)="expandedSvg.set('')">Close</button>
          </div>
          <div class="flex justify-center overflow-x-auto" [innerHTML]="svg"></div>
        </div>
      </div>
    }
  `
})
export class MarkdownViewerComponent {
  private readonly sanitizer = inject(DomSanitizer);
  readonly markdown = input<string>('');
  readonly container = viewChild<ElementRef<HTMLElement>>('container');

  readonly safeHtml = signal<SafeHtml>('');
  readonly expandedSvg = signal<SafeHtml | ''>('');

  constructor() {
    effect(() => {
      const md = this.markdown();
      const html = parseMarkdownWithAlerts(md);
      this.safeHtml.set(this.sanitizer.bypassSecurityTrustHtml(html));
      setTimeout(() => void this.renderMermaid(), 40);
    });
  }

  private async renderMermaid(): Promise<void> {
    const root = this.container()?.nativeElement;
    if (!root) return;

    const targets = root.querySelectorAll('pre code.language-mermaid, .language-mermaid, pre.mermaid');
    if (targets.length === 0) return;

    const { default: mermaid } = await import('mermaid');
    if (!mermaidInitialized) {
      const isDark = document.documentElement.dataset['theme'] === 'dark';
      mermaid.initialize({
        startOnLoad: false,
        theme: isDark ? 'dark' : 'default',
        securityLevel: 'strict',
        fontFamily: 'inherit'
      });
      mermaidInitialized = true;
    }

    targets.forEach((node, index) => {
      const code = node.textContent ?? '';
      if (!code.trim()) return;
      const parent = node.closest('pre') || node;
      const div = document.createElement('div');
      div.className = 'mermaid-diagram my-4 flex justify-center overflow-x-auto p-4 rounded-2xl border border-[var(--line)] bg-[var(--canvas)] cursor-pointer relative';
      div.id = `lifeos-mermaid-${Date.now()}-${index}`;
      div.setAttribute('data-raw-code', code.trim());
      div.textContent = code.trim();
      parent.replaceWith(div);
    });

    try {
      await mermaid.run({ nodes: Array.from(root.querySelectorAll<HTMLElement>('.mermaid-diagram')) });
    } catch {
      // Ignore partial syntax while typing in live preview.
    }

    root.querySelectorAll<HTMLElement>('.mermaid-diagram').forEach(el => {
      el.onclick = () => {
        const svg = el.querySelector('svg')?.outerHTML;
        if (svg) {
          const cleanSvg = DOMPurify.sanitize(svg, { USE_PROFILES: { svg: true, svgFilters: true } });
          this.expandedSvg.set(this.sanitizer.bypassSecurityTrustHtml(cleanSvg));
        }
      };
    });
  }
}
