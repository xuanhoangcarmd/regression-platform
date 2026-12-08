import { ChangeDetectionStrategy, Component, input, model, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

import { AppIconsConstants } from '@core/constants';

/**
 * Chip-list text input (e.g. email recipients). Typing a value and pressing Enter, comma or semicolon —
 * or leaving the field — adds it as a chip; pasted lists are split on commas, semicolons and whitespace;
 * Backspace on an empty box removes the last chip. An optional `validate` returns the error message for
 * a rejected value, shown under the field while the value stays in the box for correction.
 *
 *   <app-chip-input [(values)]="to" inputId="to" placeholder="Add recipient…" [validate]="emailValidator" />
 */
@Component({
  selector: 'app-chip-input',
  standalone: true,
  imports: [MatIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="flex flex-wrap items-center gap-1.5 rounded-lg border bg-surface-container-lowest px-2 py-1.5 focus-within:border-primary"
      [class.border-error]="error()"
      [class.border-outline-variant]="!error()"
      [class.opacity-60]="disabled()"
    >
      @for (value of values(); track value) {
        <span class="inline-flex max-w-full items-center gap-1 rounded-full bg-surface-container px-2 py-0.5 text-label-xs font-label-xs text-on-surface">
          <span class="truncate">{{ value }}</span>
          <button
            type="button"
            [attr.aria-label]="'Remove ' + value"
            class="text-secondary hover:text-on-surface disabled:cursor-not-allowed"
            [disabled]="disabled()"
            (click)="remove(value)"
          >
            <mat-icon class="text-[14px]">{{ closeIcon }}</mat-icon>
          </button>
        </span>
      }
      <input
        [id]="inputId()"
        [type]="type()"
        [placeholder]="values().length ? '' : placeholder()"
        [attr.aria-invalid]="!!error()"
        class="min-w-[160px] flex-1 bg-transparent px-1 py-0.5 text-body-sm text-on-surface outline-none placeholder:text-secondary"
        autocomplete="off"
        [disabled]="disabled()"
        [value]="draft()"
        (input)="onInput($any($event.target).value)"
        (keydown)="onKeydown($event)"
        (paste)="onPaste($event)"
        (blur)="commit()"
      />
    </div>
    @if (error(); as message) {
      <p class="mt-1 text-label-xs font-label-xs text-error">{{ message }}</p>
    }
  `,
})
export class ChipInputComponent {
  /** The chips (two-way bindable). */
  readonly values = model<string[]>([]);
  readonly inputId = input<string>('');
  readonly placeholder = input<string>('');
  readonly type = input<'text' | 'email'>('text');
  readonly disabled = input<boolean>(false);
  /** Returns the error message for a value that must not become a chip, or null to accept it. */
  readonly validate = input<((value: string) => string | null) | null>(null);

  protected readonly closeIcon = AppIconsConstants.close;
  protected readonly draft = signal('');
  protected readonly error = signal<string | null>(null);

  private static readonly separators = /[,;\s]+/;

  protected onInput(value: string): void {
    this.draft.set(value);
    this.error.set(null);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' || event.key === ',' || event.key === ';') {
      event.preventDefault();
      this.commit();
    } else if (event.key === 'Backspace' && !this.draft() && this.values().length) {
      this.values.update((list) => list.slice(0, -1));
    }
  }

  protected onPaste(event: ClipboardEvent): void {
    const text = event.clipboardData?.getData('text') ?? '';
    if (!ChipInputComponent.separators.test(text.trim())) {
      return;
    }
    event.preventDefault();
    this.add(`${this.draft()} ${text}`);
  }

  /** Turns the typed text into chip(s); an invalid value stays in the box with its error. */
  protected commit(): void {
    if (this.draft().trim()) {
      this.add(this.draft());
    }
  }

  protected remove(value: string): void {
    this.values.update((list) => list.filter((item) => item !== value));
  }

  private add(text: string): void {
    const candidates = text.split(ChipInputComponent.separators).map((item) => item.trim()).filter(Boolean);
    const rejected: string[] = [];
    let message: string | null = null;
    const accepted: string[] = [];
    for (const candidate of candidates) {
      const problem = this.validate()?.(candidate) ?? null;
      if (problem) {
        rejected.push(candidate);
        message ??= problem;
      } else if (!accepted.includes(candidate) && !this.values().includes(candidate)) {
        accepted.push(candidate);
      }
    }
    if (accepted.length) {
      this.values.update((list) => [...list, ...accepted]);
    }
    this.draft.set(rejected.join(', '));
    this.error.set(message);
  }
}
