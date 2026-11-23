import { CdkConnectedOverlay, CdkOverlayOrigin, ConnectedPosition } from '@angular/cdk/overlay';
import { NgClass } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  forwardRef,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';

/** An option of {@link ComboboxComponent}. `description` is a muted second line; both are searched. */
export interface IComboboxOption {
  value: string;
  label: string;
  description?: string;
  /** Extra text matched by the search but not shown (e.g. ids, tags). */
  keywords?: string;
}

let nextComboboxId = 0;

/**
 * Searchable select: a trigger showing the chosen option and a dropdown panel with a search box.
 * The panel opens in a CDK overlay, so it is not clipped by scrolling containers such as modals.
 * Implements ControlValueAccessor (binds to `formControlName` / `[formControl]`); value = option value.
 * Keyboard: ↑/↓ move, Enter selects, Esc closes.
 */
@Component({
  selector: 'app-combobox',
  standalone: true,
  imports: [NgClass, CdkOverlayOrigin, CdkConnectedOverlay, MatIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => ComboboxComponent), multi: true }],
  template: `
    <button
      #trigger
      type="button"
      cdkOverlayOrigin
      #origin="cdkOverlayOrigin"
      role="combobox"
      aria-haspopup="listbox"
      [attr.aria-controls]="listboxId"
      [attr.aria-expanded]="open()"
      [disabled]="disabled()"
      (click)="toggle()"
      (blur)="onTouched()"
      [ngClass]="
        error()
          ? 'border-error focus:border-error focus:ring-error'
          : 'border-outline-variant focus:border-primary-container focus:ring-primary-container'
      "
      class="flex w-full items-center gap-2 rounded-lg border bg-surface-container-lowest py-2 pl-3 pr-2 text-left text-body-sm outline-none focus:ring-2 disabled:opacity-50"
    >
      <span
        class="min-w-0 flex-1 truncate"
        [class.text-on-surface]="selected()"
        [class.text-slate-400]="!selected()"
        [attr.title]="selected() ? optionTitle(selected()!) : null"
      >
        {{ selected()?.label ?? placeholder() }}
      </span>
      @if (clearable() && selected() && !disabled()) {
        <mat-icon
          class="!h-4 !w-4 shrink-0 text-[16px] text-secondary hover:text-on-surface"
          role="button"
          aria-label="Clear selection"
          (click)="clear($event)"
          >close</mat-icon
        >
      }
      <mat-icon class="!h-5 !w-5 shrink-0 text-[20px] text-secondary">expand_more</mat-icon>
    </button>
    @if (error()) {
      <p class="mt-1 text-body-sm text-error">{{ error() }}</p>
    }

    <ng-template
      cdkConnectedOverlay
      [cdkConnectedOverlayOrigin]="origin"
      [cdkConnectedOverlayOpen]="open()"
      [cdkConnectedOverlayWidth]="panelWidth()"
      [cdkConnectedOverlayPositions]="positions"
      (overlayOutsideClick)="close()"
      (detach)="close()"
    >
      <div class="flex w-full flex-col overflow-hidden rounded-lg border border-outline-variant bg-surface-container-lowest shadow-lg">
        <div class="relative border-b border-outline-variant p-2">
          <mat-icon class="absolute left-4 top-1/2 !h-4 !w-4 -translate-y-1/2 text-[16px] text-slate-400">search</mat-icon>
          <input
            #search
            type="text"
            [placeholder]="searchPlaceholder()"
            [value]="query()"
            (input)="onSearch($event)"
            (keydown)="onKeydown($event)"
            aria-label="Search options"
            class="w-full rounded-md border border-outline-variant bg-surface-container-lowest py-1.5 pl-8 pr-3 text-body-sm text-on-surface outline-none placeholder:text-slate-400 focus:border-primary-container focus:ring-2 focus:ring-primary-container"
          />
        </div>
        <ul [id]="listboxId" role="listbox" class="max-h-72 overflow-y-auto py-1">
          @for (option of filtered(); track option.value; let i = $index) {
            <li
              role="option"
              tabindex="-1"
              [attr.aria-selected]="option.value === value()"
              (mousedown)="$event.preventDefault()"
              (click)="select(option)"
              (keydown.enter)="select(option)"
              (mouseenter)="activeIndex.set(i)"
              [title]="optionTitle(option)"
              [ngClass]="i === activeIndex() ? 'bg-surface-container-low' : ''"
              class="flex cursor-pointer items-start gap-2 px-3 py-2"
            >
              <!-- The hovered / keyboard-active row shows its full text (wraps); the others stay one line. -->
              <span class="min-w-0 flex-1">
                <span
                  class="block text-body-sm text-on-surface"
                  [ngClass]="i === activeIndex() ? 'whitespace-normal break-words' : 'truncate'"
                  [class.font-medium]="option.value === value()"
                >
                  {{ option.label }}
                </span>
                @if (option.description) {
                  <span
                    class="block text-label-xs font-label-xs text-secondary"
                    [ngClass]="i === activeIndex() ? 'whitespace-normal break-words' : 'truncate'"
                    >{{ option.description }}</span
                  >
                }
              </span>
              @if (option.value === value()) {
                <mat-icon class="!h-4 !w-4 shrink-0 text-[16px] text-primary">check</mat-icon>
              }
            </li>
          } @empty {
            <li class="px-3 py-2 text-body-sm text-secondary">{{ emptyText() }}</li>
          }
        </ul>
      </div>
    </ng-template>
  `,
})
export class ComboboxComponent implements ControlValueAccessor {
  /** Unique id linking the trigger (aria-controls) to its listbox. */
  protected readonly listboxId = `app-combobox-listbox-${nextComboboxId++}`;

  readonly options = input<IComboboxOption[]>([]);
  readonly placeholder = input<string>('Select…');
  readonly searchPlaceholder = input<string>('Search…');
  readonly emptyText = input<string>('No matches.');
  readonly error = input<string | null>(null);
  /** Show an × on the trigger to reset the value to ''. */
  readonly clearable = input<boolean>(false);

  protected readonly value = signal('');
  protected readonly disabled = signal(false);
  protected readonly open = signal(false);
  protected readonly query = signal('');
  protected readonly activeIndex = signal(0);
  protected readonly panelWidth = signal<number | string>('auto');

  protected readonly positions: ConnectedPosition[] = [
    { originX: 'start', originY: 'bottom', overlayX: 'start', overlayY: 'top', offsetY: 4 },
    { originX: 'start', originY: 'top', overlayX: 'start', overlayY: 'bottom', offsetY: -4 },
  ];

  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('search');

  protected readonly selected = computed(() => this.options().find((option) => option.value === this.value()));

  /** Options whose label / description / keywords contain every typed word (case-insensitive). */
  protected readonly filtered = computed(() => {
    const words = this.query().toLowerCase().split(/\s+/).filter(Boolean);
    if (words.length === 0) {
      return this.options();
    }
    return this.options().filter((option) => {
      const haystack = `${option.label} ${option.description ?? ''} ${option.keywords ?? ''}`.toLowerCase();
      return words.every((word) => haystack.includes(word));
    });
  });

  /** Hover text for a (possibly truncated) option: full label, plus its description on a second line. */
  protected optionTitle(option: IComboboxOption): string {
    return option.description ? `${option.label}
${option.description}` : option.label;
  }

  private onChange: (value: string) => void = () => undefined;
  protected onTouched: () => void = () => undefined;

  writeValue(value: string | null): void {
    this.value.set(value ?? '');
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
    if (isDisabled) {
      this.close();
    }
  }

  protected toggle(): void {
    if (this.open()) {
      this.close();
      return;
    }
    this.panelWidth.set(this.trigger().nativeElement.offsetWidth);
    this.query.set('');
    const selectedIndex = this.options().findIndex((option) => option.value === this.value());
    this.activeIndex.set(Math.max(0, selectedIndex));
    this.open.set(true);
    // Focus the search box once the overlay has rendered.
    setTimeout(() => this.searchInput()?.nativeElement.focus());
  }

  protected close(): void {
    if (this.open()) {
      this.open.set(false);
      this.onTouched();
    }
  }

  protected onSearch(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    this.activeIndex.set(0);
  }

  protected onKeydown(event: KeyboardEvent): void {
    const count = this.filtered().length;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.activeIndex.set(count ? (this.activeIndex() + 1) % count : 0);
        break;
      case 'ArrowUp':
        event.preventDefault();
        this.activeIndex.set(count ? (this.activeIndex() - 1 + count) % count : 0);
        break;
      case 'Enter': {
        event.preventDefault();
        const option = this.filtered()[this.activeIndex()];
        if (option) {
          this.select(option);
        }
        break;
      }
      case 'Escape':
        event.preventDefault();
        this.close();
        this.trigger().nativeElement.focus();
        break;
    }
  }

  protected select(option: IComboboxOption): void {
    this.value.set(option.value);
    this.onChange(option.value);
    this.close();
    this.trigger().nativeElement.focus();
  }

  protected clear(event: Event): void {
    event.stopPropagation();
    this.value.set('');
    this.onChange('');
  }
}
