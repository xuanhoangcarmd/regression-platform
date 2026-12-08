import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import JSZip from 'jszip';
import { Observable } from 'rxjs';

import { ProjectRouteConstants, RouteConstants } from '@core/constants';
import { StorageConstants } from '@core/constants/storage.const';
import { IProblemDetails } from '@core/models';
import { ProjectContextService } from '@core/services';

import { ReportApiService } from '../apis/report-api.service';
import { IReportExportRequest } from '../components/report-export-options/report-export-options.component';
import { IReportAiAnalysis } from '../models/report-ai.model';
import {
  IReportEmailAttachment,
  IReportEmailDraft,
  IReportEmailRecipients,
  IReportEmailSendResult,
  IReportEmailSettings,
} from '../models/report-email.model';
import { IReportDetail } from '../models/report.model';
import { ReportAiService } from './report-ai.service';
import { ReportExportService } from './report-export.service';

/** Links a report email points to (absolute, so they work from the recipient's mail client). */
export interface IReportEmailLinks {
  compareUrl: string;
  reportUrl: string;
}

/**
 * Orchestrates the report Send Mail flow: server email settings, the stored AI analysis for the
 * templates, absolute links, the remembered To / Cc lists (localStorage, per project), building the
 * attachment from the export options, and the multipart send.
 */
@Injectable({ providedIn: 'root' })
export class ReportEmailService {
  private readonly api = inject(ReportApiService);
  private readonly aiService = inject(ReportAiService);
  private readonly exportService = inject(ReportExportService);
  private readonly router = inject(Router);
  private readonly projectContext = inject(ProjectContextService);

  private static readonly emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;

  getSettings(): Observable<IReportEmailSettings> {
    return this.api.getEmailSettings();
  }

  /** The already-stored AI analysis (null when none) — templates quote it; never triggers a fresh AI run. */
  getStoredAnalysis(reportId: number): Observable<IReportAiAnalysis | null> {
    return this.aiService.getStoredAnalysis(reportId);
  }

  links(report: IReportDetail): IReportEmailLinks {
    const project = this.projectContext.code();
    return {
      compareUrl: this.absoluteUrl([RouteConstants.projects, project, ProjectRouteConstants.compare, report.compareJobId]),
      reportUrl: this.absoluteUrl([RouteConstants.projects, project, ProjectRouteConstants.reports, report.id]),
    };
  }

  /** Chip validator: the message for a value that is not an email address, null when it is one. */
  validateAddress(value: string): string | null {
    return ReportEmailService.emailPattern.test(value) ? null : `"${value}" is not a valid email address.`;
  }

  /** The server defaults first, then the browser's additions that are not already among them (case-insensitive). */
  withDefaults(defaults: string[], additions: string[]): string[] {
    const seen = new Set(defaults.map((address) => address.toLowerCase()));
    const merged = [...defaults];
    for (const address of additions) {
      if (!seen.has(address.toLowerCase())) {
        seen.add(address.toLowerCase());
        merged.push(address);
      }
    }
    return merged;
  }

  /** The addresses of a list that are not server defaults — what gets remembered in this browser. */
  withoutDefaults(defaults: string[], list: string[]): string[] {
    const skip = new Set(defaults.map((address) => address.toLowerCase()));
    return list.filter((address) => !skip.has(address.toLowerCase()));
  }

  /** The To / Cc additions last used for this project in this browser (empty when none). */
  loadRecipients(): IReportEmailRecipients {
    try {
      const raw = localStorage.getItem(this.recipientsKey());
      const parsed: unknown = raw ? JSON.parse(raw) : null;
      if (parsed && typeof parsed === 'object') {
        const record = parsed as Record<string, unknown>;
        return { to: this.stringList(record['to']), cc: this.stringList(record['cc']) };
      }
    } catch {
      // Unreadable / unavailable storage — start with empty lists.
    }
    return { to: [], cc: [] };
  }

  saveRecipients(recipients: IReportEmailRecipients): void {
    try {
      localStorage.setItem(this.recipientsKey(), JSON.stringify(recipients));
    } catch {
      // localStorage may be unavailable (private mode) — the email was still sent.
    }
  }

  /**
   * Builds the export chosen in the attachment options; PDF / Excel / JSON are wrapped in a ZIP when
   * `compress` is set (the ZIP formats are kept as they are).
   */
  async buildAttachment(
    report: IReportDetail,
    projectName: string,
    request: IReportExportRequest,
    compress: boolean,
  ): Promise<IReportEmailAttachment> {
    const file = await this.exportService.build(request.format, report, { projectName }, request.options);
    if (!compress || file.fileName.toLowerCase().endsWith('.zip')) {
      return { blob: file.blob, fileName: file.fileName };
    }
    const zip = new JSZip();
    zip.file(file.fileName, file.blob);
    const blob = await zip.generateAsync({ type: 'blob', compression: 'DEFLATE' });
    return { blob, fileName: `${file.fileName.replace(/\.[^.]+$/, '')}.zip` };
  }

  /** Makes every file name distinct (`name-2.pdf`…) so two attachments of the same format do not collide. */
  uniqueFileNames(attachments: IReportEmailAttachment[]): IReportEmailAttachment[] {
    const used = new Set<string>();
    return attachments.map((attachment) => {
      const dot = attachment.fileName.lastIndexOf('.');
      const base = dot > 0 ? attachment.fileName.slice(0, dot) : attachment.fileName;
      const extension = dot > 0 ? attachment.fileName.slice(dot) : '';
      let fileName = attachment.fileName;
      for (let n = 2; used.has(fileName.toLowerCase()); n++) {
        fileName = `${base}-${n}${extension}`;
      }
      used.add(fileName.toLowerCase());
      return { blob: attachment.blob, fileName };
    });
  }

  /** Sends the composed email (multipart: fields, both body variants + the attachments). */
  send(reportId: number, draft: IReportEmailDraft, attachments: IReportEmailAttachment[]): Observable<IReportEmailSendResult> {
    const form = new FormData();
    form.set('to', draft.to.join(', '));
    form.set('cc', draft.cc.join(', '));
    form.set('subject', draft.subject);
    form.set('body', draft.body);
    form.set('htmlBody', draft.htmlBody);
    for (const attachment of attachments) {
      form.append('attachments', attachment.blob, attachment.fileName);
    }
    return this.api.sendEmail(reportId, form);
  }

  /** A readable message for a failed send (validation errors, the server's reason, or a generic fallback). */
  describeProblem(problem: IProblemDetails): string {
    const validation = Object.values(problem.errors ?? {}).flat();
    if (validation.length) {
      return validation.join(' ');
    }
    if (problem.detail) {
      return problem.detail;
    }
    return problem.status === 0 ? 'Cannot reach the server.' : 'Sending the email failed.';
  }

  private absoluteUrl(commands: (string | number)[]): string {
    const path = this.router.serializeUrl(this.router.createUrlTree(['/', ...commands])).replace(/^\//, '');
    return new URL(path, document.baseURI).href;
  }

  private recipientsKey(): string {
    return `${StorageConstants.reportEmailRecipients}:${this.projectContext.code()}`;
  }

  private stringList(value: unknown): string[] {
    return Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : [];
  }
}
