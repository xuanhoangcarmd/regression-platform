import { ChangeDetectionStrategy, Component, input, output, viewChild } from '@angular/core';

import { ModalComponent } from '@shared/components';

import { IReportDetail } from '../../../models/report.model';
import { displayReportId } from '../../../services/report.service';
import {
  IReportExportRequest,
  ReportExportOptionsComponent,
} from '../../../components/report-export-options/report-export-options.component';

export type { IReportExportRequest } from '../../../components/report-export-options/report-export-options.component';

/** Export a report to PDF / Excel / CSV / JSON with a few content options (the options UI is shared with Send Mail). */
@Component({
  selector: 'app-report-export-modal',
  standalone: true,
  imports: [ModalComponent, ReportExportOptionsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './report-export-modal.component.html',
})
export class ReportExportModalComponent {
  readonly report = input.required<IReportDetail>();
  readonly projectName = input<string>('');
  readonly closed = output<void>();
  /** Emits the chosen format + options; the parent runs the export and shows progress on the page. */
  readonly submitted = output<IReportExportRequest>();

  protected readonly displayReportId = displayReportId;

  private readonly options = viewChild.required(ReportExportOptionsComponent);

  protected save(): void {
    // Hand the request to the parent (which runs the export + shows progress on the page) and close.
    this.submitted.emit(this.options().buildRequest());
    this.closed.emit();
  }
}
