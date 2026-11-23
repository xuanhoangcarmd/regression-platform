import { DatePipe, DecimalPipe, formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { catchError, distinctUntilChanged, forkJoin, map, of, startWith, switchMap } from 'rxjs';

import { ApiDefinitionApiService } from '@features/api-definitions/apis/api-definition-api.service';
import { ExpectedResponseApiService } from '@features/regression-runs/apis/expected-response-api.service';
import { RunApiService } from '@features/regression-runs/apis/run-api.service';
import { CompareBaselineMode } from '@features/regression-runs/models/expected-response.model';
import { IRun } from '@features/regression-runs/models/run.model';
import { displayRunId } from '@features/regression-runs/services/run.service';
import { ComboboxComponent, IComboboxOption, ISelectOption, ModalComponent, SelectComponent } from '@shared/components';

import { ICompareCreate } from '../../../models/compare.model';

/** Create a compare of two Completed runs (Run A → Run B). */
@Component({
  selector: 'app-compare-create-modal',
  standalone: true,
  imports: [DatePipe, DecimalPipe, ReactiveFormsModule, ModalComponent, SelectComponent, ComboboxComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './compare-create-modal.component.html',
})
export class CompareCreateModalComponent {
  readonly loading = input<boolean>(false);
  readonly closed = output<void>();
  readonly submitted = output<ICompareCreate>();

  private readonly runApi = inject(RunApiService);
  private readonly apiDefinitionApi = inject(ApiDefinitionApiService);
  private readonly expectedApi = inject(ExpectedResponseApiService);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly displayRunId = displayRunId;

  /** Completed runs are the only ones eligible to compare. */
  private readonly runs = toSignal(
    this.runApi.getRuns().pipe(
      map((runs) => runs.filter((run) => run.status === 'Completed')),
      catchError(() => of<IRun[]>([])),
    ),
    { initialValue: [] as IRun[] },
  );

  protected readonly form = this.formBuilder.group({
    runAId: ['', [Validators.required]],
    runBId: ['', [Validators.required]],
    apiScope: ['all'],
    baselineMode: ['Expected' as CompareBaselineMode],
    /** Default on (the original behaviour); off = key order and array order count as differences. */
    ignoreOrder: [true],
  });

  /** Filters that narrow both run pickers ('' = all). */
  protected readonly filters = this.formBuilder.group({ sprint: [''], environment: [''], datasetId: [''] });
  private readonly filterValue = toSignal(this.filters.valueChanges.pipe(startWith(this.filters.getRawValue())), {
    initialValue: this.filters.getRawValue(),
  });

  protected readonly sprintFilterOptions = computed<ISelectOption[]>(() =>
    this.distinctOptions(this.runs().map((run) => run.sprint?.trim() || null), 'All sprints'),
  );
  protected readonly environmentFilterOptions = computed<ISelectOption[]>(() =>
    this.distinctOptions(this.runs().map((run) => run.environment), 'All environments'),
  );
  protected readonly datasetFilterOptions = computed<ISelectOption[]>(() => {
    const byId = new Map<string, string>();
    for (const run of this.runs()) {
      if (run.datasetId != null) {
        byId.set(String(run.datasetId), run.datasetName ?? `Dataset ${run.datasetId}`);
      }
    }
    return [
      { value: '', label: 'All datasets' },
      ...[...byId].map(([value, label]) => ({ value, label })).sort((a, b) => a.label.localeCompare(b.label)),
    ];
  });

  protected readonly hasActiveFilter = computed(() => {
    const f = this.filterValue();
    return !!(f.sprint || f.environment || f.datasetId);
  });

  /** Completed runs matching the filters. */
  private readonly filteredRuns = computed(() => {
    const f = this.filterValue();
    return this.runs().filter(
      (run) =>
        (!f.sprint || (run.sprint?.trim() ?? '') === f.sprint) &&
        (!f.environment || run.environment === f.environment) &&
        (!f.datasetId || String(run.datasetId ?? '') === f.datasetId),
    );
  });

  /** Selected run values, so a run already picked stays visible even when the filters exclude it. */
  private readonly selectedIds = toSignal(
    this.form.valueChanges.pipe(
      startWith(this.form.getRawValue()),
      map((value) => [value.runAId, value.runBId].filter((id): id is string => !!id)),
    ),
    { initialValue: [] as string[] },
  );

  /** Searchable run options: "RUN-12 - title" + a meta line (sprint · env · dataset · language · created). */
  protected readonly runOptions = computed<IComboboxOption[]>(() => {
    const visible = new Set(this.filteredRuns().map((run) => run.id));
    const selected = new Set(this.selectedIds());
    return this.runs()
      .filter((run) => visible.has(run.id) || selected.has(String(run.id)))
      .map((run) => {
        // No dataset name here: it usually repeats the run title (still searchable via keywords).
        const description = [
          run.sprint,
          run.environment,
          run.language ?? run.configuredLanguage,
          formatDate(run.createdDate, 'dd/MM/yyyy HH:mm', 'en-US'),
        ]
          .filter(Boolean)
          .join(' · ');
        return {
          value: String(run.id),
          label: `${displayRunId(run.id)} - ${run.title}`,
          description,
          keywords: `${run.id} ${run.datasetName ?? ''} ${run.description ?? ''} ${run.runType}`,
        };
      });
  });

  /** Number of runs left after filtering (shown next to the filters). */
  protected readonly filteredCount = computed(() => this.filteredRuns().length);

  protected resetFilters(): void {
    this.filters.reset({ sprint: '', environment: '', datasetId: '' });
  }

  private distinctOptions(values: (string | null | undefined)[], allLabel: string): ISelectOption[] {
    const distinct = [...new Set(values.filter((value): value is string => !!value))].sort((a, b) =>
      b.localeCompare(a, undefined, { numeric: true }),
    );
    return [{ value: '', label: allLabel }, ...distinct.map((value) => ({ value, label: value }))];
  }

  /** Project APIs for the "specific APIs" scope. */
  protected readonly apiOptions = toSignal(
    this.apiDefinitionApi.getApis({ pageNumber: 1, pageSize: 100, isActive: true }).pipe(
      map((page) => page.items.map((api) => ({ value: String(api.id), label: api.name }) as ISelectOption)),
      catchError(() => of<ISelectOption[]>([])),
    ),
    { initialValue: [] as ISelectOption[] },
  );

  protected readonly selectedApiIds = signal<Set<number>>(new Set());

  /** Edited (expected) responses across both selected runs (null = no run selected / loading). */
  protected readonly editedCount = toSignal(
    this.form.valueChanges.pipe(
      startWith(this.form.getRawValue()),
      map((value) => [value.runAId, value.runBId].filter((id): id is string => !!id)),
      distinctUntilChanged((a, b) => a.join() === b.join()),
      switchMap((ids) =>
        ids.length
          ? forkJoin(ids.map((id) => this.expectedApi.countEdited(Number(id)).pipe(catchError(() => of(0))))).pipe(
              map((counts) => counts.reduce((sum, count) => sum + count, 0)),
            )
          : of(null),
      ),
    ),
    { initialValue: null as number | null },
  );

  constructor() {
    // Clear specific-API selection when switching back to "all".
    this.form.controls.apiScope.valueChanges.pipe(takeUntilDestroyed()).subscribe((scope) => {
      if (scope === 'all') {
        this.selectedApiIds.set(new Set());
      }
    });
  }

  /** The selected run object for a control value (for the meta line), or undefined. */
  protected selectedRun(idValue: string): IRun | undefined {
    return this.runs().find((run) => String(run.id) === idValue);
  }

  protected apiId(option: ISelectOption): number {
    return Number(option.value);
  }

  protected isApiSelected(id: number): boolean {
    return this.selectedApiIds().has(id);
  }

  protected toggleApi(id: number): void {
    this.selectedApiIds.update((current) => {
      const next = new Set(current);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }
      return next;
    });
  }

  /** Disable confirm when runs are missing/equal, or "specific" chosen with nothing selected. */
  protected isInvalid(): boolean {
    const { runAId, runBId, apiScope } = this.form.getRawValue();
    if (!runAId || !runBId || runAId === runBId) {
      return true;
    }
    return apiScope === 'specific' && this.selectedApiIds().size === 0;
  }

  protected save(): void {
    if (this.isInvalid()) {
      return;
    }
    const value = this.form.getRawValue();
    this.submitted.emit({
      runAId: Number(value.runAId),
      runBId: Number(value.runBId),
      apiIds: value.apiScope === 'specific' ? [...this.selectedApiIds()] : [],
      baselineMode: value.baselineMode,
      ignoreOrder: value.ignoreOrder,
    });
  }
}
