import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

import { IReportExportOptions, ReportExportFormat, TestResultsOutput } from '../../services/report-export.service';
import { LiveDataContextService } from '../../services/live-data-context.service';

/** The chosen export format + options (what the Export modal emits and the Send Mail attachment is built from). */
export interface IReportExportRequest {
  format: ReportExportFormat;
  options: IReportExportOptions;
}

/** One editable context rule row (fields as comma-separated text). */
interface ContextRuleDraft {
  target: string;
  fields: string;
}

interface FormatOption {
  value: ReportExportFormat;
  title: string;
  desc: string;
  icon: string;
  accent: string;
}

/**
 * The export format picker + per-format content options, shared by the Export modal and the Send Mail
 * modal (attachment). The host reads the selection with {@link buildRequest} when it is ready to export.
 */
@Component({
  selector: 'app-report-export-options',
  standalone: true,
  imports: [MatIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './report-export-options.component.html',
})
export class ReportExportOptionsComponent implements OnInit {
  /** The format pre-selected when the picker opens (Test Results starts in its ZIP output). */
  readonly initialFormat = input<ReportExportFormat>('pdf');

  protected readonly selectedFormat = signal<ReportExportFormat>('pdf');
  protected readonly includeCharts = signal(true);
  protected readonly includeDetailed = signal(true);
  /** PDF only: the compare's change patterns (AI Insights tab) as one table per API. */
  protected readonly includeChangePatterns = signal(true);
  protected readonly includeAiSummary = signal(true);
  /** Off by default; only meaningful for Excel (adds the per-field "Full API" sheet). */
  protected readonly includeFullApi = signal(false);
  /** Off by default; only meaningful for Excel (adds the focused "Field Report" sheet). */
  protected readonly includeFieldReport = signal(false);
  /** Root fields of interest for the Field Report (comma-separated; contains-match, case-insensitive). */
  protected readonly fieldReportFields = signal('LEDStatus, FF, DTCs');
  /** Test Results only: bodies inside the cells, or as linked TestCase_*.txt files in a ZIP. */
  protected readonly testResultsOutput = signal<TestResultsOutput>('excel');
  /** Live Data Result only: also split each request's fields into their own columns. */
  protected readonly liveDataSplitRequest = signal(false);
  /** Live Data Result only: one Excel file per API instead of one workbook for every API. */
  protected readonly liveDataSplitByApi = signal(false);

  private readonly liveDataContext = inject(LiveDataContextService);
  /** Live Data Result only: context-field rules, loaded from localStorage and saved on Export. */
  protected readonly contextRules = signal<ContextRuleDraft[]>(
    this.liveDataContext.rules().map((rule) => ({ target: rule.target, fields: rule.fields.join(', ') })),
  );

  /** The Test Results format has its own output choice instead of the content options. */
  protected readonly isTestResults = computed(() => this.selectedFormat() === 'testresults');
  /** The Live Data Result template is always a ZIP with linked .json files — no content options. */
  protected readonly isLiveData = computed(() => this.selectedFormat() === 'livedata');

  protected readonly outputs: { value: TestResultsOutput; title: string; desc: string }[] = [
    {
      value: 'excel',
      title: 'Excel',
      desc: 'Request / responses inside the cells (bodies longer than 32,000 characters are truncated with a marker).',
    },
    {
      value: 'file',
      title: 'Files (ZIP)',
      desc: 'Request / responses saved as TestCase_….txt files; the Excel cells link to them. Extract the ZIP, then open the workbook.',
    },
  ];

  /** Charts only apply to the PDF format. */
  protected readonly chartsDisabled = computed(() => this.selectedFormat() !== 'pdf');
  /** The change-patterns section is PDF-only (Excel has its own "Changes" sheet under detailed data). */
  protected readonly changePatternsDisabled = computed(() => this.selectedFormat() !== 'pdf');
  /** The "Full API" sheet is Excel-only. */
  protected readonly fullApiDisabled = computed(() => this.selectedFormat() !== 'excel');
  /** The "Field Report" sheet is Excel-only. */
  protected readonly fieldReportDisabled = computed(() => this.selectedFormat() !== 'excel');

  protected readonly formats: FormatOption[] = [
    { value: 'pdf', title: 'PDF Document', desc: 'Full report with charts and summary', icon: 'picture_as_pdf', accent: 'bg-red-50 text-red-600' },
    { value: 'excel', title: 'Excel Spreadsheet', desc: 'Summary + per-API sheets (.xlsx)', icon: 'grid_on', accent: 'bg-green-50 text-green-600' },
    { value: 'testresults', title: 'Test Results (Excel)', desc: 'One row per request: request, both runs\' responses, field changes, Pass/Fail', icon: 'fact_check', accent: 'bg-emerald-50 text-emerald-700' },
    { value: 'livedata', title: 'Live Data Result (ZIP)', desc: 'Flat template (Index, Test Case Id, Field, Status…) with request + both responses as linked .json files', icon: 'biotech', accent: 'bg-sky-50 text-sky-700' },
    { value: 'json', title: 'JSON File', desc: 'Structured report data as JSON', icon: 'data_object', accent: 'bg-violet-50 text-violet-600' },
  ];

  ngOnInit(): void {
    this.selectedFormat.set(this.initialFormat());
    if (this.initialFormat() === 'testresults') {
      this.testResultsOutput.set('file');
    }
  }

  protected addContextRule(): void {
    this.contextRules.update((rules) => [...rules, { target: '', fields: '' }]);
  }

  protected removeContextRule(index: number): void {
    this.contextRules.update((rules) => rules.filter((_, i) => i !== index));
  }

  protected updateContextRule(index: number, key: keyof ContextRuleDraft, value: string): void {
    this.contextRules.update((rules) => rules.map((rule, i) => (i === index ? { ...rule, [key]: value } : rule)));
  }

  /** The current selection as an export request. Live Data: also persists the context rules (localStorage). */
  buildRequest(): IReportExportRequest {
    const liveDataContextRules = this.isLiveData()
      ? this.liveDataContext.save(
          this.contextRules().map((rule) => ({ target: rule.target, fields: rule.fields.split(',') })),
        )
      : [];
    return {
      format: this.selectedFormat(),
      options: {
        includeCharts: this.includeCharts(),
        includeDetailed: this.includeDetailed(),
        includeChangePatterns: this.includeChangePatterns() && !this.changePatternsDisabled(),
        includeAiSummary: this.includeAiSummary(),
        includeFullApi: this.includeFullApi() && !this.fullApiDisabled(),
        includeFieldReport: this.includeFieldReport() && !this.fieldReportDisabled(),
        fieldReportFields: this.fieldReportFields().trim(),
        testResultsOutput: this.testResultsOutput(),
        liveDataSplitRequest: this.isLiveData() && this.liveDataSplitRequest(),
        liveDataContextRules,
        liveDataSplitByApi: this.isLiveData() && this.liveDataSplitByApi(),
      },
    };
  }
}
