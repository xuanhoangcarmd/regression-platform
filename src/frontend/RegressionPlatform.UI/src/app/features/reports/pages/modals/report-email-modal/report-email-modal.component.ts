import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
  viewChildren,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { catchError, forkJoin, of } from 'rxjs';

import { IProblemDetails } from '@core/models';
import { ChipInputComponent, ModalComponent } from '@shared/components';

import { ReportExportOptionsComponent } from '../../../components/report-export-options/report-export-options.component';
import { IReportAiAnalysis } from '../../../models/report-ai.model';
import {
  IReportEmailAttachment,
  IReportEmailContext,
  IReportEmailSendResult,
  IReportEmailSettings,
  ReportEmailTemplateId,
} from '../../../models/report-email.model';
import { IReportDetail } from '../../../models/report.model';
import { ReportEmailHtmlService } from '../../../services/report-email-html.service';
import { ReportExportFormat } from '../../../services/report-export.service';
import { ReportEmailTemplateService } from '../../../services/report-email-template.service';
import { ReportEmailService } from '../../../services/report-email.service';
import { displayReportId } from '../../../services/report.service';

/** One file to attach: which export format it starts on and whether to zip it (ZIP formats stay as they are). */
interface IAttachmentDraft {
  id: number;
  initialFormat: ReportExportFormat;
  compress: boolean;
}

/**
 * Send-report-by-email modal: pick a template (fills subject + message, both editable), To / Cc lists,
 * attach any number of exported report files (each with the same format options as Export, zipped on
 * request — e.g. the PDF plus a Test Results ZIP), then send through the server's SMTP. Emits `sent`
 * with the outcome and closes.
 */
@Component({
  selector: 'app-report-email-modal',
  standalone: true,
  imports: [MatIconModule, ModalComponent, ChipInputComponent, ReportExportOptionsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './report-email-modal.component.html',
})
export class ReportEmailModalComponent implements OnInit {
  readonly report = input.required<IReportDetail>();
  readonly projectName = input<string>('');
  readonly closed = output<void>();
  readonly sent = output<IReportEmailSendResult>();

  private readonly emailService = inject(ReportEmailService);
  private readonly templateService = inject(ReportEmailTemplateService);
  private readonly htmlService = inject(ReportEmailHtmlService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly destroyRef = inject(DestroyRef);
  /** One per attachment card, in the same order as {@link attachments}. */
  private readonly exportOptions = viewChildren(ReportExportOptionsComponent);

  protected readonly displayReportId = displayReportId;
  protected readonly templates = this.templateService.templates;
  protected readonly emailValidator = (value: string): string | null => this.emailService.validateAddress(value);

  protected readonly settings = signal<IReportEmailSettings | null>(null);
  protected readonly settingsFailed = signal(false);
  protected readonly ai = signal<IReportAiAnalysis | null>(null);

  protected readonly templateId = signal<ReportEmailTemplateId>('standard');
  protected readonly to = signal<string[]>([]);
  protected readonly cc = signal<string[]>([]);
  protected readonly subject = signal('');
  protected readonly body = signal('');
  /** True once the sender edited the subject or message — templates then stop overwriting them. */
  protected readonly edited = signal(false);
  /** Up to the server's per-email attachment count. Opens with the PDF + a Test Results ZIP. */
  protected readonly maxAttachments = 5;
  protected readonly attachments = signal<IAttachmentDraft[]>([
    { id: 1, initialFormat: 'pdf', compress: false },
    { id: 2, initialFormat: 'testresults', compress: false },
  ]);
  private nextAttachmentId = 3;
  /** Show the message as the recipient will see it (rendered HTML) instead of the editor. */
  protected readonly preview = signal(false);

  /**
   * The HTML email for the preview iframe — our own rendering of the escaped message, so bypassing the
   * sanitizer only keeps the inline styles the email layout needs.
   */
  protected readonly previewHtml = computed<SafeHtml>(() =>
    this.sanitizer.bypassSecurityTrustHtml(this.renderHtml(this.body())),
  );

  protected readonly sending = signal(false);
  protected readonly sendingStep = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly configured = computed(() => this.settings()?.configured ?? false);
  protected readonly defaultTo = computed(() => this.settings()?.defaultTo ?? []);
  protected readonly defaultCc = computed(() => this.settings()?.defaultCc ?? []);
  /** True when the server has default lists and the current lists differ from them (offers a reset). */
  protected readonly recipientsChanged = computed(
    () =>
      (this.defaultTo().length > 0 || this.defaultCc().length > 0) &&
      (!this.sameList(this.to(), this.defaultTo()) || !this.sameList(this.cc(), this.defaultCc())),
  );
  protected readonly attachmentLimitMb = computed(() => this.settings()?.maxAttachmentMb ?? 25);
  protected readonly canSend = computed(
    () =>
      this.configured() &&
      !this.sending() &&
      this.to().length > 0 &&
      this.subject().trim().length > 0 &&
      this.body().trim().length > 0,
  );

  ngOnInit(): void {
    const remembered = this.emailService.loadRecipients();
    this.to.set(remembered.to);
    this.cc.set(remembered.cc);
    // Render right away (without the AI summary) so the modal never opens empty; re-render once it is known.
    this.applyTemplate();

    forkJoin({
      settings: this.emailService.getSettings().pipe(catchError(() => of(null))),
      ai: this.emailService.getStoredAnalysis(this.report().id),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(({ settings, ai }) => {
        this.settings.set(settings);
        this.settingsFailed.set(settings === null);
        this.ai.set(ai);
        if (settings) {
          // Server defaults first, then what this browser added last time.
          this.to.set(this.emailService.withDefaults(settings.defaultTo, this.to()));
          this.cc.set(this.emailService.withDefaults(settings.defaultCc, this.cc()));
        }
        this.applyTemplate();
      });
  }

  /** Back to the server's default To / Cc lists. */
  protected resetRecipients(): void {
    this.to.set([...this.defaultTo()]);
    this.cc.set([...this.defaultCc()]);
  }

  protected selectTemplate(id: ReportEmailTemplateId): void {
    this.templateId.set(id);
    this.edited.set(false);
    this.applyTemplate();
  }

  protected resetToTemplate(): void {
    this.edited.set(false);
    this.applyTemplate();
  }

  protected addAttachment(): void {
    if (this.attachments().length >= this.maxAttachments) {
      return;
    }
    const first = this.attachments().length === 0;
    this.attachments.update((list) => [
      ...list,
      { id: this.nextAttachmentId++, initialFormat: first ? 'pdf' : 'testresults', compress: !first },
    ]);
    this.applyTemplate();
  }

  protected removeAttachment(id: number): void {
    this.attachments.update((list) => list.filter((item) => item.id !== id));
    this.applyTemplate();
  }

  protected toggleCompress(id: number): void {
    this.attachments.update((list) => list.map((item) => (item.id === id ? { ...item, compress: !item.compress } : item)));
  }

  protected onSubjectInput(value: string): void {
    this.subject.set(value);
    this.edited.set(true);
  }

  protected onBodyInput(value: string): void {
    this.body.set(value);
    this.edited.set(true);
  }

  protected async send(): Promise<void> {
    if (!this.canSend()) {
      return;
    }
    this.sending.set(true);
    this.errorMessage.set(null);

    const attachments = await this.buildAttachments();
    if (!attachments) {
      this.finishSending();
      return;
    }

    this.sendingStep.set('Sending…');
    const draft = {
      to: this.to(),
      cc: this.cc(),
      subject: this.subject().trim(),
      body: this.htmlService.toPlainText(this.body()),
      htmlBody: this.renderHtml(this.body()),
    };
    this.emailService
      .send(this.report().id, draft, attachments)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          // Remember only the additions — the defaults come from the server every time.
          this.emailService.saveRecipients({
            to: this.emailService.withoutDefaults(this.defaultTo(), draft.to),
            cc: this.emailService.withoutDefaults(this.defaultCc(), draft.cc),
          });
          this.finishSending();
          this.sent.emit(result);
          this.closed.emit();
        },
        error: (problem: IProblemDetails) => {
          this.errorMessage.set(this.emailService.describeProblem(problem));
          this.finishSending();
        },
      });
  }

  /** Builds every attachment from its export options; null (with the error shown) when one fails or they are too big. */
  private async buildAttachments(): Promise<IReportEmailAttachment[] | null> {
    const drafts = this.attachments();
    const pickers = this.exportOptions();
    const built: IReportEmailAttachment[] = [];
    for (let index = 0; index < drafts.length; index++) {
      const picker = pickers[index];
      if (!picker) {
        continue;
      }
      this.sendingStep.set(`Generating file ${index + 1} of ${drafts.length}…`);
      try {
        built.push(
          await this.emailService.buildAttachment(this.report(), this.projectName(), picker.buildRequest(), drafts[index].compress),
        );
      } catch (error) {
        console.error('Building an email attachment failed', error);
        this.errorMessage.set(`Generating file ${index + 1} failed. Try another format or remove it.`);
        return null;
      }
    }
    const totalMb = built.reduce((sum, attachment) => sum + attachment.blob.size, 0) / 1024 / 1024;
    if (totalMb > this.attachmentLimitMb()) {
      this.errorMessage.set(
        `The attachments total ${Math.round(totalMb * 10) / 10} MB; the limit is ${this.attachmentLimitMb()} MB. ` +
          'Choose smaller formats or remove a file.',
      );
      return null;
    }
    return this.emailService.uniqueFileNames(built);
  }

  private renderHtml(markup: string): string {
    return this.htmlService.renderDocument(markup, {
      projectName: this.projectName(),
      reportId: displayReportId(this.report().id),
    });
  }

  private sameList(a: string[], b: string[]): boolean {
    return a.length === b.length && a.every((value, index) => value.toLowerCase() === b[index].toLowerCase());
  }

  private finishSending(): void {
    this.sending.set(false);
    this.sendingStep.set(null);
  }

  /** Fills subject + message from the selected template, unless the sender already edited them. */
  private applyTemplate(): void {
    if (this.edited()) {
      return;
    }
    const content = this.templateService.render(this.templateId(), this.context());
    this.subject.set(content.subject);
    this.body.set(content.body);
  }

  private context(): IReportEmailContext {
    return {
      report: this.report(),
      projectName: this.projectName(),
      ...this.emailService.links(this.report()),
      ai: this.ai(),
      attachmentCount: this.attachments().length,
    };
  }
}
